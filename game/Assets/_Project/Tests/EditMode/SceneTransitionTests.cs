using System;
using System.Collections.Generic;
using HexFall.Net;
using HexFall.Tutorial.Runtime;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // The loading screen on a live panel, with a scene load the test controls.
    public class SceneTransitionTests : InputTestFixture
    {
        private const string UxmlPath = "Assets/_Project/UI/Loading/LoadingScreen.uxml";
        private const string PrefabPath = "Assets/_Project/Prefabs/UI/SceneTransition.prefab";
        private const string MenuPath = "Assets/_Project/Scenes/MainMenu.unity";
        private const float Step = 0.05f;

        private readonly List<string> _started = new List<string>();
        private readonly List<string> _direct = new List<string>();
        private TestPanel _panel;
        private SceneTransition _transition;
        private float _loaded;

        public override void Setup()
        {
            base.Setup();
            SceneTransition.ResetStatics();
            LocalInputGate.Reset();
            GameCursor.Reset();
            GameCursor.Write = _ => { };
            GameCursor.ReadLocked = () => false;
            _started.Clear();
            _direct.Clear();
            _loaded = 0f;
            SceneTransition.LoadDirect = _direct.Add;
        }

        public override void TearDown()
        {
            if (_transition != null) _transition.TearDown();
            _transition = null;
            _panel?.Dispose();
            _panel = null;
            SceneTransition.ResetStatics();
            LocalInputGate.Reset();
            GameCursor.Reset();
            MenuReturn.Clear();
            base.TearDown();
        }

        private void Build()
        {
            _panel = new TestPanel(UxmlPath);
            _transition = _panel.Host.AddComponent<SceneTransition>();
            _transition.StartLoad = scene =>
            {
                _started.Add(scene);
                _loaded = 0f;
                return () => _loaded;
            };
            _transition.PickTip = _ => 1;
            Assert.IsTrue(_transition.Build());
        }

        private void Run(float seconds)
        {
            for (var t = 0f; t < seconds - 0.001f; t += Step) _transition.Tick(Step);
        }

        private VisualElement Screen => _panel.Root.Q<VisualElement>("loading-screen");
        private string Text(string name) => _panel.Root.Q<Label>(name).text;

        [Test]
        public void Without_a_transition_the_scene_loads_directly()
        {
            SceneTransition.Load("Tutorial");
            SceneTransition.Cut("MainMenu");
            CollectionAssert.AreEqual(new[] { "Tutorial", "MainMenu" }, _direct);
            Assert.IsFalse(SceneTransition.IsBusy);
        }

        [Test]
        public void It_is_hidden_until_asked()
        {
            Build();
            _transition.Tick(Step);
            Assert.AreEqual(DisplayStyle.None, Screen.resolvedStyle.display);
            Assert.IsFalse(SceneTransition.IsBusy);
        }

        [Test]
        public void It_covers_first_then_loads_once_then_reveals()
        {
            Build();
            SceneTransition.Load("Tutorial");
            _transition.Tick(Step);
            Assert.AreEqual(DisplayStyle.Flex, Screen.style.display.value);
            Assert.IsEmpty(_started, "the old scene is still on screen");

            Run(1f);
            CollectionAssert.AreEqual(new[] { "Tutorial" }, _started);
            Assert.IsEmpty(_direct);
            Assert.AreEqual(1f, Screen.style.opacity.value);

            _loaded = 1f;
            Run(3f);
            Assert.IsFalse(SceneTransition.IsBusy);
            Assert.AreEqual(DisplayStyle.None, Screen.style.display.value);
            Assert.AreEqual(1, _started.Count);
        }

        [Test]
        public void A_cut_hides_the_old_scene_at_once()
        {
            Build();
            SceneTransition.Cut("MainMenu");
            Assert.AreEqual(1f, Screen.style.opacity.value);
            Assert.AreEqual(DisplayStyle.Flex, Screen.style.display.value);
        }

        [Test]
        public void It_says_where_the_player_is_going()
        {
            Build();
            SceneTransition.Load(MenuBootstrap.TutorialScene);
            Assert.AreEqual("Tutorial", Text("loading-title"));
            Assert.AreEqual("Preparing the courtyard…", Text("loading-status"));
            Assert.AreEqual(LoadingText.Tips[1], Text("loading-tip"));

            SceneTransition.Load(MenuBootstrap.MenuScene);
            Assert.AreEqual("Lobby", Text("loading-title"));
            Assert.AreEqual("Returning to the lobby…", Text("loading-status"));
        }

        [Test]
        public void The_circle_fills_with_the_load()
        {
            Build();
            var circle = _panel.Root.Q<RuneProgressElement>("loading-progress");
            SceneTransition.Cut("Tutorial");
            Run(0.1f);
            _loaded = 0.5f;
            Run(1f);
            Assert.That(circle.Value, Is.GreaterThan(0.3f).And.LessThan(0.7f));
        }

        [Test]
        public void The_player_input_is_held_until_the_new_scene_shows()
        {
            Build();
            SceneTransition.Load("Tutorial");
            Assert.IsTrue(LocalInputGate.Blocked);
            Run(1f);
            Assert.IsTrue(LocalInputGate.Blocked);
            _loaded = 1f;
            Run(3f);
            Assert.IsFalse(LocalInputGate.Blocked);
        }

        [Test]
        public void A_scene_can_ask_for_time_after_it_loaded()
        {
            Build();
            var shown = false;
            SceneTransition.Load("MainMenu");
            Run(1f);
            SceneTransition.WaitFor(() => shown);
            _loaded = 1f;
            Run(3f);
            Assert.AreEqual(1f, Screen.style.opacity.value);

            shown = true;
            Run(2f);
            Assert.IsFalse(SceneTransition.IsBusy);
        }

        [Test]
        public void A_scene_that_never_gets_ready_is_shown_anyway()
        {
            Build();
            SceneTransition.Cut("MainMenu");
            Run(0.1f);
            SceneTransition.WaitFor(() => false);
            _loaded = 1f;
            Run(30f);
            Assert.IsFalse(SceneTransition.IsBusy);
        }

        [Test]
        public void A_wait_from_a_scene_that_is_already_showing_is_ignored()
        {
            Build();
            SceneTransition.WaitFor(() => false);
            SceneTransition.Cut("Tutorial");
            Run(0.1f);
            _loaded = 1f;
            Run(2f);
            Assert.IsFalse(SceneTransition.IsBusy);
        }

        [Test]
        public void Asking_twice_before_the_load_starts_loads_the_last_one_only()
        {
            Build();
            SceneTransition.Load("Tutorial");
            SceneTransition.Load("MainMenu");
            Run(1f);
            CollectionAssert.AreEqual(new[] { "MainMenu" }, _started);
        }

        [Test]
        public void A_scene_asked_for_during_a_load_follows_it_without_showing_the_first()
        {
            Build();
            SceneTransition.Cut("Tutorial");
            Run(0.5f);
            SceneTransition.Cut("MainMenu");
            Run(0.5f);
            CollectionAssert.AreEqual(new[] { "Tutorial" }, _started, "one load at a time");

            _loaded = 1f;
            _transition.Tick(Step);
            _transition.Tick(Step);
            CollectionAssert.AreEqual(new[] { "Tutorial", "MainMenu" }, _started);
            Assert.AreEqual(1f, Screen.style.opacity.value);

            _loaded = 1f;
            Run(3f);
            Assert.IsFalse(SceneTransition.IsBusy);
        }

        [Test]
        public void Leaving_while_it_reveals_covers_again()
        {
            Build();
            SceneTransition.Cut("Tutorial");
            Run(0.1f);
            _loaded = 1f;
            for (var i = 0; i < 100 && Screen.style.opacity.value >= 1f; i++) _transition.Tick(Step);
            Assert.IsTrue(SceneTransition.IsBusy);

            SceneTransition.Load("MainMenu");
            Run(1f);
            CollectionAssert.AreEqual(new[] { "Tutorial", "MainMenu" }, _started);
            Assert.IsTrue(LocalInputGate.Blocked);
        }

        [Test]
        public void Only_the_first_one_stays()
        {
            Build();
            using (var second = new TestPanel(UxmlPath))
            {
                Assert.IsFalse(second.Host.AddComponent<SceneTransition>().Build());
            }
            SceneTransition.Load("Tutorial");
            Assert.IsEmpty(_direct);
        }

        [Test]
        public void Taking_it_down_midway_gives_the_input_back()
        {
            Build();
            SceneTransition.Load("Tutorial");
            _transition.TearDown();
            Assert.IsFalse(LocalInputGate.Blocked);
            Assert.IsFalse(SceneTransition.IsBusy);
        }

        [Test]
        public void Escape_does_not_open_the_options_behind_the_screen()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Build();
            using (var game = new TestPanel("Assets/_Project/UI/Menu/OptionsMenu.uxml"))
            {
                var menu = game.Host.AddComponent<GameOptionsMenu>();
                menu.Frame = () => 1;
                menu.Build();
                try
                {
                    SceneTransition.Load("MainMenu");
                    Press(keyboard.escapeKey);
                    Assert.IsFalse(menu.IsOpen);
                }
                finally
                {
                    menu.TearDown();
                }
            }
        }

        // The arena: Netcode owns the load, the screen only follows it.
        private bool _spawned;

        private void Follow(float limitSeconds = 60f)
        {
            _spawned = false;
            SceneTransition.Follow(MatchScenes.Arena, () => _loaded, () => _spawned, limitSeconds);
        }

        [Test]
        public void Following_a_load_without_a_transition_does_nothing()
        {
            Follow();
            Assert.IsFalse(SceneTransition.IsBusy);
            Assert.IsEmpty(_direct);
        }

        [Test]
        public void Following_a_load_covers_at_once_and_starts_none()
        {
            Build();
            Follow();
            Assert.AreEqual(1f, Screen.style.opacity.value);
            Assert.AreEqual("The Arena", Text("loading-title"));
            Assert.AreEqual("Opening the arena…", Text("loading-status"));
            Assert.IsTrue(LocalInputGate.Blocked);
            Run(1f);
            Assert.IsEmpty(_started);
        }

        [Test]
        public void A_loaded_arena_waits_for_the_others_until_the_wizard_is_in()
        {
            Build();
            var circle = _panel.Root.Q<RuneProgressElement>("loading-progress");
            Follow();
            _loaded = 0.5f;
            Run(1f);
            Assert.IsFalse(Screen.ClassListContains("loading--waiting"));

            _loaded = 1f;
            Run(20f);
            Assert.IsTrue(Screen.ClassListContains("loading--waiting"));
            Assert.AreEqual("Waiting for the other players…", Text("loading-status"));
            Assert.AreEqual(1f, circle.Value);
            Assert.AreEqual(1f, Screen.style.opacity.value);

            _spawned = true;
            _transition.Tick(Step);
            _transition.Tick(Step);
            Assert.IsFalse(LocalInputGate.Blocked, "a wizard in the arena can be hit");
            Run(1f);
            Assert.IsFalse(SceneTransition.IsBusy);
        }

        [Test]
        public void An_arena_whose_wizard_never_comes_is_shown_after_its_own_limit()
        {
            Build();
            Follow(30f);
            _loaded = 1f;
            Run(25f);
            Assert.IsTrue(SceneTransition.HoldsInput);
            Run(10f);
            Assert.IsFalse(SceneTransition.IsBusy);
        }

        [Test]
        public void A_match_lost_while_waiting_goes_to_the_menu_still_covered()
        {
            Build();
            Follow();
            _loaded = 1f;
            Run(2f);

            SceneTransition.Cut(MenuBootstrap.MenuScene);
            Assert.AreEqual("Returning to the lobby…", Text("loading-status"));
            Assert.IsFalse(Screen.ClassListContains("loading--waiting"));
            Run(0.2f);

            CollectionAssert.AreEqual(new[] { MenuBootstrap.MenuScene }, _started);
            Assert.AreEqual(1f, Screen.style.opacity.value);
            Run(20f);
            Assert.IsFalse(Screen.ClassListContains("loading--waiting"));
            _loaded = 1f;
            Run(2f);
            Assert.IsFalse(SceneTransition.IsBusy, "the menu does not wait for a wizard");
        }

        [Test]
        public void The_client_entering_the_arena_is_followed_until_it_has_a_wizard()
        {
            Build();
            var host = new GameObject("Manager");
            try
            {
                var manager = host.AddComponent<NetworkManager>();
                var attempt = new ConnectionAttempt(3f);
                var connection = MatchConnection.Attach(manager, new PlayerSession("Ash_Mage", true), attempt, _ => { });

                connection.OnSceneLoad(manager.LocalClientId, MatchScenes.Waiting, LoadSceneMode.Additive, null);
                Assert.IsFalse(SceneTransition.IsBusy);

                connection.OnSceneLoad(manager.LocalClientId, MatchScenes.Arena, LoadSceneMode.Single, null);
                Run(5f);
                Assert.AreEqual("Waiting for the other players…", Text("loading-status"));
                Assert.IsTrue(SceneTransition.HoldsInput);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void A_lock_the_game_lets_go_behind_the_screen_does_not_open_the_options()
        {
            var locked = false;
            GameCursor.Write = value => locked = value;
            GameCursor.ReadLocked = () => locked;
            Build();
            using (var game = new TestPanel("Assets/_Project/UI/Menu/OptionsMenu.uxml"))
            {
                var menu = game.Host.AddComponent<GameOptionsMenu>();
                menu.Frame = () => 1;
                menu.Build();
                // What the wizard's input reader does with the gate.
                LocalInputGate.BlockedChanged += blocked => GameCursor.Request(!blocked);
                GameCursor.Request(true);
                try
                {
                    menu.Tick(1f);
                    SceneTransition.Cut("Tutorial");
                    menu.Tick(1f);
                    Run(0.1f);
                    _loaded = 1f;
                    Run(3f);
                    Assert.IsTrue(locked, "the new scene takes it again");
                    menu.Tick(1f);
                    Assert.IsFalse(menu.IsOpen);

                    locked = false;
                    menu.Tick(0.1f);
                    Assert.IsTrue(menu.IsOpen, "a real loss after the reveal still counts");
                }
                finally
                {
                    menu.TearDown();
                }
            }
        }

        [Test]
        public void The_ways_out_of_a_game_go_through_it()
        {
            Build();
            var host = new GameObject("Exit");
            try
            {
                host.AddComponent<TutorialExit>().ReturnToLobby();
                Assert.IsTrue(SceneTransition.IsBusy);
                Assert.IsTrue(LocalInputGate.Blocked);
                Assert.Less(Screen.style.opacity.value, 1f, "the tutorial fades out");

                MatchConnection.LoadMenu(MatchConnection.MenuScene);
                Assert.AreEqual(1f, Screen.style.opacity.value, "the match is already gone");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void The_menu_scene_ships_one_with_its_screen_over_everything()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab);
            var document = prefab.GetComponent<UIDocument>();
            Assert.AreEqual(UxmlPath, AssetDatabase.GetAssetPath(document.visualTreeAsset));
            var options = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/_Project/UI/Menu/OptionsPanelSettings.asset");
            Assert.Greater(document.panelSettings.sortingOrder, options.sortingOrder);

            var scene = SceneManager.GetSceneByPath(MenuPath);
            var opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(MenuPath, OpenSceneMode.Additive);
            try
            {
                var found = 0;
                foreach (var root in scene.GetRootGameObjects())
                {
                    // It outlives the scene, which only root objects can.
                    if (root.GetComponent<SceneTransition>() == null) continue;
                    found++;
                    Assert.AreSame(prefab, PrefabUtility.GetCorrespondingObjectFromSource(root));
                }
                Assert.AreEqual(1, found);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using HexFall.Net;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // The menu inside a match or the tutorial, on a live panel and with test devices.
    public class GameOptionsMenuTests : InputTestFixture
    {
        private const string UxmlPath = "Assets/_Project/UI/Menu/OptionsMenu.uxml";

        private readonly List<string> _loads = new List<string>();
        private TestPanel _panel;
        private VisualElement _root;
        private GameOptionsMenu _menu;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private Gamepad _gamepad;
        private Action<string> _originalLoadMenu;
        private int _frame;
        private bool _locked;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _gamepad = InputSystem.AddDevice<Gamepad>();
            _frame = 0;
            _locked = false;
            LocalInputGate.Reset();
            GameCursor.Reset();
            // A browser that always grants the lock, until a test says otherwise.
            GameCursor.Write = locked => _locked = locked;
            GameCursor.ReadLocked = () => _locked;
            GameSettings.Replace(new SoundSettings(), new ControlSettings(), new DisplaySettings());
            _loads.Clear();
            _originalLoadMenu = MatchConnection.LoadMenu;
            MatchConnection.LoadMenu = _loads.Add;
        }

        public override void TearDown()
        {
            if (_menu != null) _menu.TearDown();
            _menu = null;
            _panel?.Dispose();
            _panel = null;
            MatchConnection.LoadMenu = _originalLoadMenu;
            MenuReturn.Clear();
            GameSettings.Reload();
            LocalInputGate.Reset();
            GameCursor.Reset();
            base.TearDown();
        }

        private void Build(OptionsContext context = OptionsContext.Match)
        {
            _panel = new TestPanel(UxmlPath);
            _root = _panel.Root;
            _menu = _panel.Host.AddComponent<GameOptionsMenu>();
            _menu.Context = context;
            _menu.Frame = () => _frame;
            _menu.Build();
        }

        private VisualElement Find(string name)
        {
            var element = _root.Q<VisualElement>(name);
            Assert.IsNotNull(element, name);
            return element;
        }

        private bool Shown(string name) => Find(name).style.display.value != DisplayStyle.None;

        private void PressButton(string name) => TestPanel.Press(Find(name));

        private void Tap(UnityEngine.InputSystem.Controls.ButtonControl button)
        {
            Press(button);
            Release(button);
        }

        // Esc as the game receives it: the action first, then the panel's events, all in one frame.
        private void Escape()
        {
            Press(_keyboard.escapeKey);
            var target = _root.focusController.focusedElement as VisualElement ?? _root.panel.visualTree;
            using (var down = KeyDownEvent.GetPooled('\0', KeyCode.Escape, EventModifiers.None))
            {
                down.target = target;
                target.SendEvent(down);
            }
            using (var cancel = NavigationCancelEvent.GetPooled())
            {
                cancel.target = target;
                target.SendEvent(cancel);
            }
            Release(_keyboard.escapeKey);
        }

        private void OpenByEscape()
        {
            Escape();
            Assert.IsTrue(_menu.IsOpen);
            _frame++;
        }

        [Test]
        public void Escape_opens_it_blocks_the_wizard_and_frees_the_cursor()
        {
            Build();
            GameCursor.Request(true);
            Assert.IsFalse(Shown("options-menu"));

            Escape();

            Assert.IsTrue(_menu.IsOpen, "the opening press does not close it");
            Assert.IsTrue(Shown("options-menu"));
            Assert.IsTrue(LocalInputGate.Blocked);
            Assert.IsFalse(GameCursor.Wanted);
            Assert.IsFalse(_locked);
        }

        [Test]
        public void Resume_closes_it_and_opens_the_gate()
        {
            Build();
            OpenByEscape();

            PressButton("options-resume");

            Assert.IsFalse(_menu.IsOpen);
            Assert.IsFalse(LocalInputGate.Blocked);
        }

        [Test]
        public void Escape_closes_it_and_that_press_does_not_reopen_it()
        {
            Build();
            OpenByEscape();

            Escape();

            Assert.IsFalse(_menu.IsOpen);
            Assert.IsFalse(LocalInputGate.Blocked);
        }

        // The panel may get the press before the action does.
        [Test]
        public void An_action_arriving_after_the_panel_closed_it_does_not_reopen_it()
        {
            Build();
            OpenByEscape();
            var target = (VisualElement)_root.focusController.focusedElement;
            using (var cancel = NavigationCancelEvent.GetPooled())
            {
                cancel.target = target;
                target.SendEvent(cancel);
            }

            Tap(_keyboard.escapeKey);
            Assert.IsFalse(_menu.IsOpen);

            _frame++;
            Tap(_keyboard.escapeKey);
            Assert.IsTrue(_menu.IsOpen);
        }

        [Test]
        public void Gamepad_start_opens_and_closes_it()
        {
            Build();

            Tap(_gamepad.startButton);
            Assert.IsTrue(_menu.IsOpen);

            _frame++;
            Tap(_gamepad.startButton);
            Assert.IsFalse(_menu.IsOpen);
            Assert.IsFalse(LocalInputGate.Blocked);
        }

        [Test]
        public void Losing_a_held_lock_opens_it()
        {
            Build();
            GameCursor.Request(true);
            _menu.Tick(0.5f);
            Assert.IsFalse(_menu.IsOpen);

            _locked = false;
            _menu.Tick(0.25f);

            Assert.IsTrue(_menu.IsOpen);
            Assert.IsTrue(LocalInputGate.Blocked);
        }

        [Test]
        public void A_click_retries_a_refused_lock_without_opening_it()
        {
            Build();
            GameCursor.Request(true);
            _locked = false;
            _menu.Tick(0.25f);
            Assert.IsFalse(_menu.IsOpen);

            Tap(_mouse.leftButton);

            Assert.IsTrue(_locked);
            Assert.IsFalse(_menu.IsOpen);
        }

        // Closing with Esc is no gesture a browser accepts, so the first key of play takes the cursor back.
        [Test]
        public void A_key_retries_a_refused_lock_without_opening_it()
        {
            Build();
            GameCursor.Request(true);
            _locked = false;

            Tap(_keyboard.wKey);

            Assert.IsTrue(_locked);
            Assert.IsFalse(_menu.IsOpen);
        }

        [Test]
        public void A_click_retries_a_refused_lock_while_a_key_is_held()
        {
            Build();
            Press(_keyboard.wKey);
            GameCursor.Request(true);
            _locked = false;

            Tap(_mouse.leftButton);

            Assert.IsTrue(_locked);
        }

        [Test]
        public void Letting_go_of_a_key_or_the_button_asks_for_nothing()
        {
            Build();
            Press(_keyboard.wKey);
            Press(_mouse.leftButton);
            GameCursor.Request(true);
            _locked = false;

            Release(_keyboard.wKey);
            Release(_mouse.leftButton);

            Assert.IsFalse(_locked);
        }

        [Test]
        public void A_key_locks_nothing_when_the_game_wants_no_lock_or_the_menu_is_open()
        {
            Build();
            Tap(_keyboard.wKey);
            Assert.IsFalse(_locked);

            OpenByEscape();
            GameCursor.Request(true);
            _locked = false;
            Tap(_keyboard.wKey);

            Assert.IsFalse(_locked);
        }

        [Test]
        public void Escape_never_asks_for_the_lock_it_is_about_to_free()
        {
            Build();
            GameCursor.Request(true);
            _locked = false;
            var asked = 0;
            GameCursor.Write = locked => asked += locked ? 1 : 0;

            Press(_keyboard.escapeKey);

            Assert.AreEqual(0, asked);
            Assert.IsTrue(_menu.IsOpen);
        }

        [Test]
        public void A_click_locks_nothing_when_the_game_wants_no_lock_or_the_menu_is_open()
        {
            Build();
            Tap(_mouse.leftButton);
            Assert.IsFalse(_locked);

            OpenByEscape();
            // Something behind the menu asking for the lock must not be served by a click on the menu.
            GameCursor.Request(true);
            _locked = false;
            Tap(_mouse.leftButton);

            Assert.IsFalse(_locked);
        }

        [TestCase(OptionsContext.Match, "The match keeps running. You can still take damage.")]
        [TestCase(OptionsContext.Tutorial, "The game keeps running. You can still take damage.")]
        public void It_says_the_game_goes_on_and_offers_the_way_back(OptionsContext context, string banner)
        {
            Build(context);

            OpenByEscape();

            Assert.AreEqual(banner, ((Label)Find("options-banner-text")).text);
            Assert.AreEqual("RESUME", ((Button)Find("options-resume")).text);
            Assert.IsTrue(Shown("options-leave"));
        }

        [Test]
        public void Confirming_the_way_back_leaves_once_with_the_gate_open_and_the_cursor_free()
        {
            Build();
            _panel.Host.AddComponent<MatchExit>();
            // The player's input reader locks the cursor again when the gate opens.
            LocalInputGate.BlockedChanged += blocked => GameCursor.Request(!blocked);
            OpenByEscape();

            PressButton("options-leave");
            PressButton("options-confirm-leave");
            PressButton("options-confirm-leave");

            CollectionAssert.AreEqual(new[] { MenuBootstrap.MenuScene }, _loads);
            Assert.IsFalse(_menu.IsOpen);
            Assert.IsFalse(LocalInputGate.Blocked);
            Assert.IsFalse(GameCursor.Wanted);
            Assert.IsFalse(_locked);
        }

        [Test]
        public void Cancelling_the_confirmation_stays()
        {
            Build();
            _panel.Host.AddComponent<MatchExit>();
            OpenByEscape();

            PressButton("options-leave");
            PressButton("options-stay");

            CollectionAssert.IsEmpty(_loads);
            Assert.IsTrue(_menu.IsOpen);
            Assert.IsTrue(LocalInputGate.Blocked);
        }

        [Test]
        public void A_missing_exit_is_reported_and_the_menu_stays()
        {
            Build();
            OpenByEscape();
            LogAssert.Expect(LogType.Error, "GameOptionsMenu has no IGameExit next to it: cannot return to the lobby.");

            PressButton("options-leave");
            PressButton("options-confirm-leave");

            Assert.IsTrue(_menu.IsOpen);
        }

        [Test]
        public void Going_away_while_open_opens_the_gate()
        {
            Build();
            OpenByEscape();

            _menu.TearDown();

            Assert.IsFalse(LocalInputGate.Blocked);
            Tap(_keyboard.escapeKey);
            Assert.IsFalse(LocalInputGate.Blocked, "it stopped listening");
        }

        [Test]
        public void Going_away_while_closed_leaves_another_blocker_alone()
        {
            Build();
            LocalInputGate.SetBlocked(true);

            _menu.TearDown();

            Assert.IsTrue(LocalInputGate.Blocked);
        }

        // The dedicated server loads the arena scene.
        [Test]
        public void Without_graphics_it_does_nothing()
        {
            _panel = new TestPanel(UxmlPath);
            _root = _panel.Root;
            _menu = _panel.Host.AddComponent<GameOptionsMenu>();
            _menu.HasGraphics = () => false;

            _menu.Build();
            Tap(_keyboard.escapeKey);
            _menu.Tick(1f);

            Assert.IsFalse(_menu.IsOpen);
            Assert.IsFalse(LocalInputGate.Blocked);
        }
    }
}

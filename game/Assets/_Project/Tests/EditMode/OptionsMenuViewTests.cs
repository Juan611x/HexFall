using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HexFall.UI.Tests
{
    public class OptionsMenuViewTests
    {
        private const string UxmlPath = "Assets/_Project/UI/Menu/OptionsMenu.uxml";
        private const string ControlsPath = "Assets/_Project/Input/HexFallControls.inputactions";

        private TestPanel _panel;
        private VisualElement _root;
        private OptionsMenuView _view;
        private readonly List<string> _raised = new List<string>();
        private int _frame;

        [SetUp]
        public void SetUp()
        {
            _panel = new TestPanel(UxmlPath);
            _root = _panel.Root;
            _view = new OptionsMenuView(_root) { Frame = () => _frame };
            _raised.Clear();
            _frame = 0;
            _view.TabSelected += tab => _raised.Add("tab " + tab);
            _view.ResumeRequested += () => _raised.Add("resume");
            _view.ResetRequested += () => _raised.Add("reset");
            _view.LeaveAsked += () => _raised.Add("leave?");
            _view.LeaveCancelled += () => _raised.Add("stay");
            _view.LeaveConfirmed += () => _raised.Add("leave");
            _view.BackRequested += () => _raised.Add("back");
            _view.MasterMuteToggled += () => _raised.Add("mute master");
            _view.MasterLevelChanged += level => _raised.Add("master " + level);
            _view.ChannelMuteToggled += channel => _raised.Add("mute " + channel);
            _view.ChannelLevelChanged += (channel, level) => _raised.Add(channel + " " + level);
            _view.SensitivityChanged += value => _raised.Add("sensitivity " + Mathf.RoundToInt(value * 10f));
            _view.InvertYToggled += () => _raised.Add("invert");
            _view.FullscreenToggled += () => _raised.Add("fullscreen");
            _view.FieldOfViewChanged += degrees => _raised.Add("fov " + degrees);
            _view.ShowFpsToggled += () => _raised.Add("fps");
        }

        [TearDown]
        public void TearDown()
        {
            _view.Dispose();
            _panel.Dispose();
        }

        private VisualElement Find(string name)
        {
            var element = _root.Q<VisualElement>(name);
            Assert.IsNotNull(element, name);
            return element;
        }

        private static bool Shown(VisualElement element) => element.style.display.value != DisplayStyle.None;

        private static OptionsMenuState State(Action<OptionsMenuState> change = null)
        {
            var full = new SoundChannelState(100, false, false, "100%");
            var state = new OptionsMenuState
            {
                IsOpen = true,
                MainLabel = "CLOSE",
                Master = full,
                Music = full,
                Effects = full,
                Ambience = full,
                Sensitivity = 1f,
                SensitivityText = "1.0x",
                FieldOfView = 40,
                FieldOfViewText = "40\u00b0"
            };
            change?.Invoke(state);
            return state;
        }

        private static OptionsMenuState InMatch(Action<OptionsMenuState> change = null) => State(state =>
        {
            state.Banner = "The match keeps running. You can still take damage.";
            state.MainLabel = "RESUME";
            state.CanLeave = true;
            state.ConfirmTitle = "Leave the match?";
            state.ConfirmText = "You go back to the lobby and lose your score in this match.";
            change?.Invoke(state);
        });

        [Test]
        public void A_closed_menu_is_hidden_and_the_template_starts_closed()
        {
            Assert.AreEqual(DisplayStyle.None, Find("options-menu").resolvedStyle.display);

            _view.Render(State());
            Assert.IsTrue(Shown(Find("options-menu")));

            _view.Render(State(s => s.IsOpen = false));
            Assert.IsFalse(Shown(Find("options-menu")));
        }

        [Test]
        public void The_menu_never_lets_a_click_make_the_menu_wizard_cast()
        {
            Assert.IsTrue(Find("options-menu").ClassListContains(MenuClickCastReaction.NoCastClass));
            Assert.AreEqual(PickingMode.Position, Find("options-menu").pickingMode, "clicks stay in the menu");
            Assert.AreEqual(PickingMode.Ignore, Find("options-root").pickingMode, "a closed menu takes no clicks");
        }

        [Test]
        public void Without_a_game_behind_there_is_no_banner_and_no_way_to_leave()
        {
            _view.Render(State());

            Assert.IsFalse(Shown(Find("options-banner")));
            Assert.IsFalse(Shown(Find("options-leave")));
            Assert.IsFalse(Shown(Find("options-confirm")));
            Assert.AreEqual("CLOSE", ((Button)Find("options-resume")).text);
        }

        [Test]
        public void In_a_match_the_banner_and_the_way_out_show()
        {
            _view.Render(InMatch());

            Assert.IsTrue(Shown(Find("options-banner")));
            Assert.AreEqual("The match keeps running. You can still take damage.", ((Label)Find("options-banner-text")).text);
            Assert.IsTrue(Shown(Find("options-leave")));
            Assert.AreEqual("RESUME", ((Button)Find("options-resume")).text);
            Assert.IsFalse(Shown(Find("options-confirm")));
        }

        [Test]
        public void The_confirmation_covers_the_menu_and_takes_the_focus()
        {
            _view.Render(InMatch());

            _view.Render(InMatch(s => s.ConfirmOpen = true));

            Assert.IsTrue(Shown(Find("options-confirm")));
            Assert.AreEqual("Leave the match?", ((Label)Find("options-confirm-title")).text);
            Assert.AreEqual("You go back to the lobby and lose your score in this match.",
                ((Label)Find("options-confirm-text")).text);
            Assert.IsFalse(Find("options-panel").enabledSelf, "nothing behind it can be reached");
            Assert.AreSame(Find("options-stay"), _root.focusController.focusedElement);

            _view.Render(InMatch());

            Assert.IsFalse(Shown(Find("options-confirm")));
            Assert.IsTrue(Find("options-panel").enabledSelf);
            Assert.AreSame(Find("options-tab-sound"), _root.focusController.focusedElement);
        }

        [Test]
        public void Opening_focuses_the_shown_tab_and_closing_drops_the_focus()
        {
            _view.Render(State(s => s.Tab = OptionsTab.Controls));
            Assert.AreSame(Find("options-tab-controls"), _root.focusController.focusedElement);

            _view.Render(State(s => s.IsOpen = false));

            Assert.IsNull(_root.focusController.focusedElement, "Enter must not press a hidden button");
        }

        [TestCase(OptionsTab.Sound, "sound")]
        [TestCase(OptionsTab.Controls, "controls")]
        [TestCase(OptionsTab.Display, "display")]
        public void Only_the_selected_tab_and_its_page_are_marked(OptionsTab tab, string name)
        {
            _view.Render(State(s => s.Tab = tab));

            foreach (var other in new[] { "sound", "controls", "display" })
            {
                var selected = other == name;
                Assert.AreEqual(selected, Shown(Find("options-page-" + other)), other);
                Assert.AreEqual(selected, Find("options-tab-" + other).ClassListContains("options__tab--on"), other);
            }
        }

        [Test]
        public void A_channel_shows_its_level_mute_and_dimming()
        {
            _view.Render(State(s =>
            {
                s.Master = new SoundChannelState(80, false, false, "80%");
                s.Music = new SoundChannelState(60, true, true, "Off");
                s.Effects = new SoundChannelState(40, false, true, "Off");
                s.Ambience = new SoundChannelState(70, false, false, "70%");
            }));

            Assert.AreEqual("80%", ((Label)Find("options-master-value")).text);
            Assert.AreEqual(80f, ((Slider)Find("options-master-slider")).value);
            Assert.AreEqual(80f, Find("options-master-slider").Q(className: "options__fill").style.width.value.value);
            Assert.IsFalse(Find("options-master").ClassListContains("options__channel--off"));

            Assert.AreEqual("Off", ((Label)Find("options-music-value")).text);
            Assert.IsTrue(Find("options-music").ClassListContains("options__channel--off"));
            Assert.IsTrue(Find("options-music-mute").ClassListContains("options__mute--on"));
            Assert.AreEqual(IconKind.SpeakerOff, ((IconElement)Find("options-music-mute-icon")).kind);

            // Silenced by the master: dimmed, but its own mute stays off.
            Assert.IsTrue(Find("options-effects").ClassListContains("options__channel--off"));
            Assert.IsFalse(Find("options-effects-mute").ClassListContains("options__mute--on"));
            Assert.AreEqual(IconKind.Speaker, ((IconElement)Find("options-effects-mute-icon")).kind);
            Assert.AreEqual(70f, ((Slider)Find("options-ambience-slider")).value);
        }

        [Test]
        public void The_controls_and_display_values_and_switches_are_shown()
        {
            _view.Render(State(s =>
            {
                s.Sensitivity = 1.55f;
                s.SensitivityText = "1.6x";
                s.InvertY = true;
                s.Fullscreen = true;
                s.FieldOfView = 50;
                s.FieldOfViewText = "50\u00b0";
            }));

            Assert.AreEqual("1.6x", ((Label)Find("options-sensitivity-value")).text);
            Assert.AreEqual(1.55f, ((Slider)Find("options-sensitivity-slider")).value);
            Assert.AreEqual(50f, ((Slider)Find("options-fov-slider")).value);
            Assert.AreEqual(50f, Find("options-fov-slider").Q(className: "options__fill").style.width.value.value, 0.01f);
            Assert.AreEqual("50\u00b0", ((Label)Find("options-fov-value")).text);
            AssertSwitch("options-invert", true);
            AssertSwitch("options-fullscreen", true);
            AssertSwitch("options-show-fps", false);
        }

        private void AssertSwitch(string name, bool on)
        {
            var button = Find(name);
            Assert.AreEqual(on, button.ClassListContains("options__switch--on"), name);
            Assert.AreEqual(on ? "On" : "Off", button.Q<Label>(className: "options__switch-text").text, name);
        }

        [Test]
        public void Showing_values_raises_nothing()
        {
            _view.Render(State(s =>
            {
                s.Master = new SoundChannelState(35, false, false, "35%");
                s.Sensitivity = 2f;
                s.FieldOfView = 60;
            }));

            CollectionAssert.IsEmpty(_raised);
        }

        [TestCase("options-tab-sound", "tab Sound")]
        [TestCase("options-tab-controls", "tab Controls")]
        [TestCase("options-tab-display", "tab Display")]
        [TestCase("options-resume", "resume")]
        [TestCase("options-leave", "leave?")]
        [TestCase("options-stay", "stay")]
        [TestCase("options-confirm-leave", "leave")]
        [TestCase("options-reset", "reset")]
        [TestCase("options-master-mute", "mute master")]
        [TestCase("options-music-mute", "mute Music")]
        [TestCase("options-effects-mute", "mute Effects")]
        [TestCase("options-ambience-mute", "mute Ambience")]
        [TestCase("options-invert", "invert")]
        [TestCase("options-fullscreen", "fullscreen")]
        [TestCase("options-show-fps", "fps")]
        public void Each_button_raises_its_request(string name, string expected)
        {
            _view.Render(InMatch(s => s.ConfirmOpen = name == "options-stay" || name == "options-confirm-leave"));

            TestPanel.Press(Find(name));

            CollectionAssert.AreEqual(new[] { expected }, _raised);
        }

        [TestCase("options-master-slider", 37f, "master 35")]
        [TestCase("options-music-slider", 62f, "Music 60")]
        [TestCase("options-effects-slider", 3f, "Effects 5")]
        [TestCase("options-ambience-slider", 0f, "Ambience 0")]
        [TestCase("options-sensitivity-slider", 1.2345f, "sensitivity 12")]
        [TestCase("options-fov-slider", 52.6f, "fov 53")]
        public void Dragging_a_slider_raises_the_stepped_value_at_once(string name, float dragged, string expected)
        {
            _view.Render(State());
            var slider = (Slider)Find(name);

            slider.value = dragged;

            CollectionAssert.AreEqual(new[] { expected }, _raised);
            var fill = slider.Q(className: "options__fill").style.width.value.value;
            Assert.AreEqual((slider.value - slider.lowValue) / (slider.highValue - slider.lowValue) * 100f, fill, 0.01f);
        }

        [TestCase("options-master-slider", 50f, "master 45", "master 50")]
        [TestCase("options-music-slider", 50f, "Music 45", "Music 50")]
        [TestCase("options-sensitivity-slider", 1f, "sensitivity 9", "sensitivity 10")]
        [TestCase("options-fov-slider", 50f, "fov 49", "fov 50")]
        public void Left_and_right_move_a_slider_one_whole_step(string name, float start, string left, string right)
        {
            _view.Render(State());
            var slider = (Slider)Find(name);
            slider.SetValueWithoutNotify(start);
            slider.Focus();

            SendMove(NavigationMoveEvent.Direction.Left);
            SendMove(NavigationMoveEvent.Direction.Right);

            CollectionAssert.AreEqual(new[] { left, right }, _raised);
            Assert.AreEqual(start, slider.value, 0.001f);
            Assert.AreSame(slider, _root.focusController.focusedElement, "the focus stays on the slider");
        }

        [Test]
        public void A_slider_stops_at_its_ends()
        {
            _view.Render(State());
            var slider = (Slider)Find("options-master-slider");
            slider.SetValueWithoutNotify(100f);
            slider.Focus();

            SendMove(NavigationMoveEvent.Direction.Right);

            Assert.AreEqual(100f, slider.value);
            CollectionAssert.IsEmpty(_raised);
        }

        // With a page size, a click on the track only moves one page towards the pointer.
        [TestCase("options-master-slider")]
        [TestCase("options-sensitivity-slider")]
        [TestCase("options-fov-slider")]
        public void A_click_on_the_track_jumps_to_the_pointer(string name) =>
            Assert.AreEqual(0f, ((Slider)Find(name)).pageSize);

        private void SendMove(NavigationMoveEvent.Direction direction)
        {
            var target = (VisualElement)_root.focusController.focusedElement;
            using (var move = NavigationMoveEvent.GetPooled(direction))
            {
                move.target = target;
                target.SendEvent(move);
            }
        }

        private void SendKey(KeyCode key)
        {
            var target = _root.focusController.focusedElement as VisualElement ?? _root.panel.visualTree;
            using (var down = KeyDownEvent.GetPooled('\0', key, EventModifiers.None))
            {
                down.target = target;
                target.SendEvent(down);
            }
        }

        private void SendCancel()
        {
            var target = _root.focusController.focusedElement as VisualElement ?? _root.panel.visualTree;
            using (var cancel = NavigationCancelEvent.GetPooled())
            {
                cancel.target = target;
                target.SendEvent(cancel);
            }
        }

        [Test]
        public void Escape_asks_to_go_back_once_even_with_nothing_focused()
        {
            _view.Render(State());
            (_root.focusController.focusedElement as VisualElement)?.Blur();

            _frame++;
            // One press of Esc raises both a key and a cancel event in the same frame.
            SendKey(KeyCode.Escape);
            SendCancel();
            CollectionAssert.AreEqual(new[] { "back" }, _raised);

            _frame++;
            SendCancel();
            CollectionAssert.AreEqual(new[] { "back", "back" }, _raised);
        }

        // The press of Esc that opened the menu reaches the panel in that same frame.
        [Test]
        public void Escape_in_the_frame_the_menu_opened_asks_nothing()
        {
            _view.Render(State());

            SendKey(KeyCode.Escape);
            SendCancel();
            CollectionAssert.IsEmpty(_raised);

            _frame++;
            // Rendering an already open menu again does not use up the frame.
            _view.Render(State());
            SendKey(KeyCode.Escape);
            CollectionAssert.AreEqual(new[] { "back" }, _raised);
        }

        [Test]
        public void Other_keys_and_a_closed_menu_ask_nothing()
        {
            _view.Render(State());
            _frame++;
            SendKey(KeyCode.A);
            CollectionAssert.IsEmpty(_raised);

            _view.Render(State(s => s.IsOpen = false));
            SendKey(KeyCode.Escape);
            _frame++;
            SendCancel();

            CollectionAssert.IsEmpty(_raised);
        }

        [Test]
        public void A_disposed_view_stops_listening_to_the_panel()
        {
            _view.Render(State());
            _frame++;

            _view.Dispose();
            SendKey(KeyCode.Escape);

            CollectionAssert.IsEmpty(_raised);
        }

        // The keys a player sees must be the ones the actions are bound to.
        [Test]
        public void The_key_list_matches_the_keyboard_and_mouse_bindings()
        {
            var shown = Find("options-keys").Query<VisualElement>(className: "options__key-row").ToList()
                .ToDictionary(row => row.Q<Label>(className: "options__key-name").text,
                    row => row.Q<Label>(className: "options__key").text);
            var actions = new Dictionary<string, string>
            {
                { "Move", "Move" }, { "Attack", "Cast" }, { "Jump", "Jump / climb" }, { "Parry", "Shield" },
                { "Sprint", "Run" }, { "Interact", "Interact" }, { "Crouch", "Crouch / slide" },
                { "Scoreboard", "Standings" }, { "Look", "Look" }
            };
            var keys = new Dictionary<string, string>
            {
                { "<Keyboard>/w", "W" }, { "<Keyboard>/a", "A" }, { "<Keyboard>/s", "S" }, { "<Keyboard>/d", "D" },
                { "<Keyboard>/space", "Space" }, { "<Keyboard>/leftShift", "Shift" }, { "<Keyboard>/e", "E" },
                { "<Keyboard>/c", "C" }, { "<Keyboard>/tab", "Tab" }, { "<Mouse>/leftButton", "Left click" },
                { "<Mouse>/rightButton", "Right click" }, { "<Pointer>/delta", "Mouse" }
            };
            var map = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath).FindActionMap("Player", true);

            foreach (var action in map.actions)
            {
                Assert.IsTrue(actions.TryGetValue(action.name, out var label), "no row for the action " + action.name);
                var bound = action.bindings
                    .Where(binding => !binding.isComposite && (binding.groups ?? "").Contains("KeyboardMouse"))
                    .Select(binding => keys[binding.path])
                    // WASD reads as written on the keys: up, left, down, right.
                    .OrderBy(key => "WASD".IndexOf(key, StringComparison.Ordinal));
                Assert.IsTrue(shown.TryGetValue(label, out var text), "no row " + label);
                Assert.AreEqual(string.Join(" ", bound), text, label);
            }

            // Esc opens the menu itself and is not an action.
            Assert.AreEqual("Esc", shown["Options"]);
            Assert.AreEqual(map.actions.Count + 1, shown.Count);
        }

        [Test]
        public void The_frame_rate_shows_only_when_asked_and_updates_in_windows()
        {
            var counter = (FpsCounterElement)Find("options-fps");
            _view.Render(State(s => s.IsOpen = false));
            Assert.IsFalse(Shown(counter));

            _view.Render(State(s =>
            {
                s.IsOpen = false;
                s.ShowFps = true;
            }));
            Assert.IsTrue(Shown(counter), "it stays with the menu closed");

            for (var i = 0; i < 15; i++) _view.Tick(1f / 64f);
            Assert.AreEqual(string.Empty, counter.text);
            _view.Tick(1f / 64f);
            Assert.AreEqual("64 FPS", counter.text);
        }

        [Test]
        public void With_the_presenter_a_drag_applies_live_and_back_steps_out()
        {
            var sound = new SoundSettings();
            using (var menu = new OptionsMenuPresenter(_view, OptionsContext.Match, sound, new ControlSettings(),
                new DisplaySettings(), new ScreenFullscreen()))
            {
                menu.Open();

                ((Slider)Find("options-music-slider")).value = 45f;
                Assert.AreEqual(45, sound.GetLevel(SoundChannel.Music));
                Assert.AreEqual("45%", ((Label)Find("options-music-value")).text);

                TestPanel.Press(Find("options-leave"));
                _frame++;
                SendKey(KeyCode.Escape);
                Assert.IsFalse(Shown(Find("options-confirm")));
                Assert.IsTrue(menu.IsOpen);

                _frame++;
                SendKey(KeyCode.Escape);
                Assert.IsFalse(menu.IsOpen);
                Assert.IsFalse(Shown(Find("options-menu")));
            }
        }
    }
}

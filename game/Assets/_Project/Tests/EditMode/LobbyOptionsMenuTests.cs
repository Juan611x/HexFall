using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace HexFall.UI.Tests
{
    // The menu as the menu scene mounts it: inside the shared screen layout, opened by its gear.
    public class LobbyOptionsMenuTests
    {
        private const string LayoutPath = "Assets/_Project/UI/Templates/ScreenLayout.uxml";

        private sealed class SpyWizard : IWizardAnimator
        {
            public int Casts;
            public void Cast() => Casts++;
        }

        private sealed class Windowed : IFullscreen
        {
            public bool IsFullscreen => false;
            public void SetFullscreen(bool fullscreen) { }
        }

        private TestPanel _panel;
        private VisualElement _root;
        private SoundSettings _sound;
        private DisplaySettings _display;
        private LobbyOptionsMenu _options;
        private int _frame;

        [SetUp]
        public void SetUp()
        {
            _panel = new TestPanel(LayoutPath);
            _root = _panel.Root;
            _sound = new SoundSettings();
            _display = new DisplaySettings();
            _options = new LobbyOptionsMenu(_root, _sound, new ControlSettings(), _display, new Windowed())
            {
                Frame = () => _frame
            };
        }

        [TearDown]
        public void TearDown()
        {
            _options.Dispose();
            _panel.Dispose();
        }

        private VisualElement Find(string name)
        {
            var element = _root.Q<VisualElement>(name);
            Assert.IsNotNull(element, name);
            return element;
        }

        private bool MenuShown => Find("options-menu").style.display.value != DisplayStyle.None;

        private void AssertBackground(bool enabled)
        {
            Assert.AreEqual(enabled, Find("screen-content").enabledSelf, "screen");
            Assert.AreEqual(enabled, Find("back-button").enabledSelf, "back");
            Assert.AreEqual(enabled, Find("settings-button").enabledSelf, "gear");
        }

        [Test]
        public void The_layout_mounts_the_menu_over_the_screens_and_under_the_scanlines()
        {
            var layout = Find("layout-root");
            var options = Find("options");

            Assert.AreSame(layout, options.parent);
            Assert.Greater(layout.IndexOf(options), layout.IndexOf(Find("screen-content")));
            Assert.Greater(layout.IndexOf(options), layout.IndexOf(Find("back-button")));
            Assert.Greater(layout.IndexOf(options), layout.IndexOf(Find("settings-button")));
            Assert.Less(layout.IndexOf(options), layout.IndexOf(Find("scanlines")));
            Assert.AreEqual(PickingMode.Ignore, options.pickingMode, "a closed menu takes no clicks");
        }

        // The gear belongs to the layout, not to a screen, so every menu screen has it from the title on.
        [Test]
        public void The_gear_of_the_layout_opens_it()
        {
            Assert.AreEqual(DisplayStyle.Flex, Find("settings-button").style.display.value);

            TestPanel.Press(Find("settings-button"));

            Assert.IsTrue(_options.IsOpen);
        }

        [Test]
        public void The_gear_is_hidden_until_there_is_a_menu_to_open()
        {
            _options.Dispose();
            Assert.AreEqual(DisplayStyle.None, Find("settings-button").style.display.value);

            using (var fresh = new TestPanel(LayoutPath))
                Assert.AreEqual(DisplayStyle.None, fresh.Root.Q("settings-button").resolvedStyle.display);
        }

        [Test]
        public void The_sound_popover_is_gone()
        {
            Assert.IsNull(_root.Q("sound-mixer"));
            Assert.IsNull(_root.Q("sound-trigger"));
        }

        [Test]
        public void Opening_shows_the_lobby_menu_and_holds_back_the_screen_behind()
        {
            Assert.IsFalse(MenuShown);
            AssertBackground(true);

            _options.Open();

            Assert.IsTrue(_options.IsOpen);
            Assert.IsTrue(MenuShown);
            Assert.AreEqual("CLOSE", ((Button)Find("options-resume")).text);
            Assert.AreEqual(DisplayStyle.None, Find("options-banner").style.display.value);
            Assert.AreEqual(DisplayStyle.None, Find("options-leave").style.display.value);
            AssertBackground(false);
        }

        [Test]
        public void The_close_button_closes_it()
        {
            _options.Open();

            TestPanel.Press(Find("options-resume"));

            Assert.IsFalse(_options.IsOpen);
            Assert.IsFalse(MenuShown);
            AssertBackground(true);
        }

        [Test]
        public void Escape_closes_it()
        {
            _options.Open();
            _frame++;

            var target = (VisualElement)_root.focusController.focusedElement;
            using (var down = KeyDownEvent.GetPooled('\0', KeyCode.Escape, EventModifiers.None))
            {
                down.target = target;
                target.SendEvent(down);
            }

            Assert.IsFalse(_options.IsOpen);
            AssertBackground(true);
        }

        [Test]
        public void Clicks_on_the_gear_and_inside_the_menu_never_cast()
        {
            var wizard = new SpyWizard();
            var reaction = new MenuClickCastReaction(wizard);
            _options.Open();

            reaction.OnClick(Find("options-resume"));
            reaction.OnClick(Find("options-music-mute"));
            reaction.OnClick(Find("options-menu"));
            reaction.OnClick(Find("settings-button"));

            Assert.AreEqual(0, wizard.Casts);
        }

        [Test]
        public void The_frame_rate_shows_in_the_menu_scene_with_the_menu_closed()
        {
            var counter = (FpsCounterElement)Find("options-fps");
            _display.SetShowFps(true);

            for (var i = 0; i < 16; i++) _options.Tick(1f / 64f);

            Assert.AreEqual(DisplayStyle.Flex, counter.style.display.value);
            Assert.AreEqual("64 FPS", counter.text);
        }

        // The arena can load while the menu is open: the menu scene goes away with it.
        [Test]
        public void Disposing_while_open_gives_the_screen_back_and_stops_listening()
        {
            _options.Open();
            var value = (Label)Find("options-music-value");

            _options.Dispose();
            _sound.SetLevel(SoundChannel.Music, 20);

            AssertBackground(true);
            Assert.AreEqual("100%", value.text);
        }
    }
}

using System;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class OptionsMenuPresenterTests
    {
        private sealed class FakeView : IOptionsMenuView
        {
            public event Action<OptionsTab> TabSelected;
            public event Action ResumeRequested;
            public event Action ResetRequested;
            public event Action LeaveAsked;
            public event Action LeaveCancelled;
            public event Action LeaveConfirmed;
            public event Action BackRequested;
            public event Action MasterMuteToggled;
            public event Action<int> MasterLevelChanged;
            public event Action<SoundChannel> ChannelMuteToggled;
            public event Action<SoundChannel, int> ChannelLevelChanged;
            public event Action<float> SensitivityChanged;
            public event Action InvertYToggled;
            public event Action FullscreenToggled;
            public event Action<int> FieldOfViewChanged;
            public event Action ShowFpsToggled;

            public OptionsMenuState Last = new OptionsMenuState();
            public int Renders;
            public float Ticked;

            public void Render(OptionsMenuState state)
            {
                Last = state;
                Renders++;
            }

            public void Tick(float deltaSeconds) => Ticked += deltaSeconds;

            public void Tab(OptionsTab tab) => TabSelected?.Invoke(tab);
            public void Resume() => ResumeRequested?.Invoke();
            public void Reset() => ResetRequested?.Invoke();
            public void AskLeave() => LeaveAsked?.Invoke();
            public void Stay() => LeaveCancelled?.Invoke();
            public void ConfirmLeave() => LeaveConfirmed?.Invoke();
            public void Back() => BackRequested?.Invoke();
            public void MuteMaster() => MasterMuteToggled?.Invoke();
            public void MasterLevel(int level) => MasterLevelChanged?.Invoke(level);
            public void Mute(SoundChannel channel) => ChannelMuteToggled?.Invoke(channel);
            public void Level(SoundChannel channel, int level) => ChannelLevelChanged?.Invoke(channel, level);
            public void Sensitivity(float value) => SensitivityChanged?.Invoke(value);
            public void InvertY() => InvertYToggled?.Invoke();
            public void Fullscreen() => FullscreenToggled?.Invoke();
            public void FieldOfView(int degrees) => FieldOfViewChanged?.Invoke(degrees);
            public void ShowFps() => ShowFpsToggled?.Invoke();
        }

        private sealed class FakeFullscreen : IFullscreen
        {
            public bool IsFullscreen { get; set; }
            public int Requests;
            public bool Requested;

            // Like the real one, the screen mode changes later, not in the call.
            public void SetFullscreen(bool fullscreen)
            {
                Requests++;
                Requested = fullscreen;
            }
        }

        private FakeView _view;
        private SoundSettings _sound;
        private ControlSettings _controls;
        private DisplaySettings _display;
        private FakeFullscreen _screen;
        private OptionsMenuPresenter _menu;
        private int _opened;
        private int _closed;
        private int _left;

        [SetUp]
        public void SetUp()
        {
            _sound = new SoundSettings();
            _controls = new ControlSettings();
            _display = new DisplaySettings();
            _screen = new FakeFullscreen();
            Create(OptionsContext.Match);
        }

        private void Create(OptionsContext context)
        {
            _menu?.Dispose();
            _view = new FakeView();
            _menu = new OptionsMenuPresenter(_view, context, _sound, _controls, _display, _screen);
            _opened = _closed = _left = 0;
            _menu.Opened += () => _opened++;
            _menu.Closed += () => _closed++;
            _menu.LeaveRequested += () => _left++;
        }

        [Test]
        public void It_starts_closed_and_opening_and_closing_are_announced_once()
        {
            Assert.IsFalse(_menu.IsOpen);
            Assert.AreEqual(1, _view.Renders);
            Assert.IsFalse(_view.Last.IsOpen);

            _menu.Open();
            _menu.Open();
            Assert.IsTrue(_menu.IsOpen);
            Assert.IsTrue(_view.Last.IsOpen);
            Assert.AreEqual(1, _opened);

            _menu.Close();
            _menu.Close();
            Assert.IsFalse(_menu.IsOpen);
            Assert.IsFalse(_view.Last.IsOpen);
            Assert.AreEqual(1, _closed);
        }

        [TestCase(OptionsContext.Lobby, null, "CLOSE", false)]
        [TestCase(OptionsContext.Match, "The match keeps running. You can still take damage.", "RESUME", true)]
        [TestCase(OptionsContext.Tutorial, "The game keeps running. You can still take damage.", "RESUME", true)]
        public void The_context_decides_the_banner_and_the_actions(OptionsContext context, string banner,
            string main, bool canLeave)
        {
            Create(context);
            _menu.Open();

            Assert.AreEqual(banner, _view.Last.Banner);
            Assert.AreEqual(main, _view.Last.MainLabel);
            Assert.AreEqual(canLeave, _view.Last.CanLeave);
        }

        [TestCase(OptionsContext.Match, "Leave the match?", "You go back to the lobby and lose your score in this match.")]
        [TestCase(OptionsContext.Tutorial, "Leave the tutorial?", "You go back to the lobby. Next time the tutorial starts from the beginning.")]
        public void Leaving_asks_first_and_is_requested_only_on_confirm(OptionsContext context, string title, string text)
        {
            Create(context);
            _menu.Open();

            _view.AskLeave();
            Assert.IsTrue(_view.Last.ConfirmOpen);
            Assert.AreEqual(title, _view.Last.ConfirmTitle);
            Assert.AreEqual(text, _view.Last.ConfirmText);
            Assert.AreEqual(0, _left);

            _view.Stay();
            Assert.IsFalse(_view.Last.ConfirmOpen);
            Assert.IsTrue(_menu.IsOpen);

            _view.AskLeave();
            _view.ConfirmLeave();
            Assert.AreEqual(1, _left);
        }

        [Test]
        public void The_lobby_has_nothing_to_leave()
        {
            Create(OptionsContext.Lobby);
            _menu.Open();

            _view.AskLeave();
            _view.ConfirmLeave();

            Assert.IsFalse(_view.Last.ConfirmOpen);
            Assert.AreEqual(0, _left);
        }

        [Test]
        public void Back_closes_the_confirmation_first_and_then_the_menu()
        {
            _menu.Open();
            _view.AskLeave();

            _menu.Back();
            Assert.IsFalse(_view.Last.ConfirmOpen);
            Assert.IsTrue(_menu.IsOpen);

            _view.Back();
            Assert.IsFalse(_menu.IsOpen);
            Assert.AreEqual(1, _closed);

            _menu.Back();
            Assert.IsFalse(_menu.IsOpen);
            Assert.AreEqual(1, _closed);
            Assert.AreEqual(1, _opened);
        }

        [Test]
        public void Opening_again_shows_no_old_confirmation()
        {
            _menu.Open();
            _view.AskLeave();
            _menu.Close();

            _menu.Open();

            Assert.IsFalse(_view.Last.ConfirmOpen);
        }

        [Test]
        public void Resume_closes_the_menu()
        {
            _menu.Open();

            _view.Resume();

            Assert.IsFalse(_menu.IsOpen);
            Assert.AreEqual(1, _closed);
        }

        [Test]
        public void It_opens_on_sound_and_remembers_the_tab()
        {
            _menu.Open();
            Assert.AreEqual(OptionsTab.Sound, _view.Last.Tab);

            _view.Tab(OptionsTab.Display);
            _menu.Close();
            _menu.Open();

            Assert.AreEqual(OptionsTab.Display, _view.Last.Tab);
        }

        [Test]
        public void Volumes_apply_at_once_and_read_as_a_percentage()
        {
            _view.MasterLevel(80);
            _view.Level(SoundChannel.Music, 60);
            _view.Level(SoundChannel.Effects, 0);
            _view.Level(SoundChannel.Ambience, 70);

            Assert.AreEqual(80, _sound.MasterLevel);
            Assert.AreEqual(60, _sound.GetLevel(SoundChannel.Music));
            Assert.AreEqual("80%", _view.Last.Master.ValueText);
            Assert.AreEqual(80, _view.Last.Master.Level);
            Assert.AreEqual("60%", _view.Last.Music.ValueText);
            Assert.AreEqual("0%", _view.Last.Effects.ValueText);
            Assert.AreEqual(70, _view.Last.Ambience.Level);
        }

        [Test]
        public void Muting_a_channel_dims_only_that_channel_and_keeps_its_level()
        {
            _view.Level(SoundChannel.Music, 40);
            _view.Mute(SoundChannel.Music);

            Assert.IsTrue(_view.Last.Music.Muted);
            Assert.IsTrue(_view.Last.Music.Dimmed);
            Assert.AreEqual("Off", _view.Last.Music.ValueText);
            Assert.AreEqual(40, _view.Last.Music.Level);
            Assert.IsFalse(_view.Last.Effects.Dimmed);
            Assert.IsFalse(_view.Last.Master.Dimmed);
        }

        [Test]
        public void Moving_a_slider_unmutes_its_channel()
        {
            _view.Mute(SoundChannel.Effects);
            _view.Level(SoundChannel.Effects, 50);
            _view.MuteMaster();
            _view.MasterLevel(30);

            Assert.IsFalse(_view.Last.Effects.Muted);
            Assert.IsFalse(_view.Last.Master.Muted);
            Assert.AreEqual("50%", _view.Last.Effects.ValueText);
            Assert.AreEqual("30%", _view.Last.Master.ValueText);
        }

        [Test]
        public void The_master_mute_dims_every_channel_without_changing_their_flags()
        {
            _view.MuteMaster();

            var state = _view.Last;
            foreach (var channel in new[] { state.Master, state.Music, state.Effects, state.Ambience })
            {
                Assert.IsTrue(channel.Dimmed);
                Assert.AreEqual("Off", channel.ValueText);
            }

            Assert.IsTrue(state.Master.Muted);
            Assert.IsFalse(state.Music.Muted);
            Assert.IsFalse(state.Effects.Muted);
            Assert.IsFalse(state.Ambience.Muted);

            _sound.SetLevel(SoundChannel.Music, 30);
            _view.MuteMaster();
            Assert.AreEqual("30%", _view.Last.Music.ValueText, "unmuting gives each channel its own level back");
        }

        [Test]
        public void Controls_apply_at_once()
        {
            Assert.AreEqual("1.0x", _view.Last.SensitivityText);

            _view.Sensitivity(2.3f);
            _view.InvertY();

            Assert.AreEqual(2.3f, _controls.MouseSensitivity);
            Assert.IsTrue(_controls.InvertY);
            Assert.AreEqual("2.3x", _view.Last.SensitivityText);
            Assert.AreEqual(2.3f, _view.Last.Sensitivity);
            Assert.IsTrue(_view.Last.InvertY);
        }

        [Test]
        public void Display_settings_apply_at_once()
        {
            Assert.AreEqual("40\u00b0", _view.Last.FieldOfViewText);

            _view.FieldOfView(55);
            _view.ShowFps();

            Assert.AreEqual(55, _display.FieldOfView);
            Assert.IsTrue(_display.ShowFps);
            Assert.AreEqual(55, _view.Last.FieldOfView);
            Assert.AreEqual("55\u00b0", _view.Last.FieldOfViewText);
            Assert.IsTrue(_view.Last.ShowFps);
        }

        [Test]
        public void Changes_made_elsewhere_are_shown()
        {
            _sound.SetLevel(SoundChannel.Effects, 15);
            Assert.AreEqual("15%", _view.Last.Effects.ValueText);

            _controls.SetInvertY(true);
            Assert.IsTrue(_view.Last.InvertY);

            _display.SetShowFps(true);
            Assert.IsTrue(_view.Last.ShowFps);
        }

        [TestCase(OptionsTab.Sound)]
        [TestCase(OptionsTab.Controls)]
        [TestCase(OptionsTab.Display)]
        public void Reset_restores_only_the_visible_tab(OptionsTab tab)
        {
            _sound.SetLevel(SoundChannel.Music, 20);
            _controls.SetInvertY(true);
            _display.SetFieldOfView(60);
            _screen.IsFullscreen = true;
            _menu.Open();
            _view.Tab(tab);

            _view.Reset();

            Assert.AreEqual(tab == OptionsTab.Sound ? 100 : 20, _sound.GetLevel(SoundChannel.Music));
            Assert.AreEqual(tab != OptionsTab.Controls, _controls.InvertY);
            Assert.AreEqual(tab == OptionsTab.Display ? 40 : 60, _display.FieldOfView);
            Assert.AreEqual(0, _screen.Requests, "fullscreen is not a saved setting");
        }

        [Test]
        public void The_fullscreen_switch_asks_for_the_opposite_and_shows_only_the_real_state()
        {
            _menu.Open();

            _view.Fullscreen();
            Assert.AreEqual(1, _screen.Requests);
            Assert.IsTrue(_screen.Requested);
            Assert.IsFalse(_view.Last.Fullscreen, "not granted yet");

            _screen.IsFullscreen = true;
            _menu.Tick(0.1f);
            Assert.IsTrue(_view.Last.Fullscreen);

            _view.Fullscreen();
            Assert.IsFalse(_screen.Requested);
        }

        [Test]
        public void Leaving_fullscreen_from_the_browser_is_noticed_while_open()
        {
            _screen.IsFullscreen = true;
            _menu.Open();
            Assert.IsTrue(_view.Last.Fullscreen);

            _screen.IsFullscreen = false;
            _menu.Tick(0.1f);

            Assert.IsFalse(_view.Last.Fullscreen);
        }

        [Test]
        public void Ticking_renders_nothing_while_nothing_changes_and_keeps_the_view_ticking()
        {
            _menu.Open();
            var renders = _view.Renders;

            _menu.Tick(0.1f);
            _menu.Tick(0.1f);

            Assert.AreEqual(renders, _view.Renders);
            Assert.AreEqual(0.2f, _view.Ticked, 0.0001f);
        }

        [Test]
        public void Disposing_stops_reacting_to_the_view_and_the_settings()
        {
            _menu.Dispose();
            var renders = _view.Renders;

            _view.Level(SoundChannel.Music, 10);
            _view.InvertY();
            _view.ShowFps();
            _sound.SetLevel(SoundChannel.Effects, 10);
            _controls.SetMouseSensitivity(2f);
            _display.SetFieldOfView(50);

            Assert.AreEqual(renders, _view.Renders);
            Assert.AreEqual(100, _sound.GetLevel(SoundChannel.Music));
            Assert.IsFalse(_controls.InvertY);
            Assert.IsFalse(_display.ShowFps);
        }
    }
}

using System;
using System.Globalization;

namespace HexFall.UI
{
    // The options menu, the same one everywhere. It only applies settings and says what it shows: whoever hosts it
    // holds back the input, frees the cursor and leaves the game. It never pauses anything.
    public sealed class OptionsMenuPresenter : IDisposable, ITickable
    {
        private readonly IOptionsMenuView _view;
        private readonly OptionsContext _context;
        private readonly SoundSettings _sound;
        private readonly ControlSettings _controls;
        private readonly DisplaySettings _display;
        private readonly IFullscreen _fullscreen;
        private OptionsTab _tab = OptionsTab.Sound;
        private bool _confirming;
        private bool _shownFullscreen;

        public OptionsMenuPresenter(IOptionsMenuView view, OptionsContext context, SoundSettings sound,
            ControlSettings controls, DisplaySettings display, IFullscreen fullscreen)
        {
            _view = view;
            _context = context;
            _sound = sound;
            _controls = controls;
            _display = display;
            _fullscreen = fullscreen;
            _view.TabSelected += OnTabSelected;
            _view.ResumeRequested += Close;
            _view.ResetRequested += OnReset;
            _view.LeaveAsked += OnLeaveAsked;
            _view.LeaveCancelled += OnLeaveCancelled;
            _view.LeaveConfirmed += OnLeaveConfirmed;
            _view.BackRequested += Back;
            _view.MasterMuteToggled += _sound.ToggleMasterMuted;
            _view.MasterLevelChanged += _sound.SetMasterLevel;
            _view.ChannelMuteToggled += _sound.ToggleChannelMuted;
            _view.ChannelLevelChanged += _sound.SetLevel;
            _view.SensitivityChanged += _controls.SetMouseSensitivity;
            _view.InvertYToggled += OnInvertYToggled;
            _view.FullscreenToggled += OnFullscreenToggled;
            _view.FieldOfViewChanged += _display.SetFieldOfView;
            _view.ShowFpsToggled += OnShowFpsToggled;
            _sound.Changed += Render;
            _controls.Changed += Render;
            _display.Changed += Render;
            Render();
        }

        public event Action Opened;
        public event Action Closed;
        public event Action LeaveRequested;

        public bool IsOpen { get; private set; }

        private bool CanLeave => _context != OptionsContext.Lobby;

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            _confirming = false;
            Render();
            Opened?.Invoke();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _confirming = false;
            Render();
            Closed?.Invoke();
        }

        // What Esc does: it steps out of the confirmation first, then out of the menu.
        public void Back()
        {
            if (_confirming) OnLeaveCancelled();
            else Close();
        }

        public void Tick(float deltaSeconds)
        {
            _view.Tick(deltaSeconds);
            // The browser leaves fullscreen by itself (Esc), so the switch follows the real state.
            if (IsOpen && _fullscreen.IsFullscreen != _shownFullscreen) Render();
        }

        public void Dispose()
        {
            _view.TabSelected -= OnTabSelected;
            _view.ResumeRequested -= Close;
            _view.ResetRequested -= OnReset;
            _view.LeaveAsked -= OnLeaveAsked;
            _view.LeaveCancelled -= OnLeaveCancelled;
            _view.LeaveConfirmed -= OnLeaveConfirmed;
            _view.BackRequested -= Back;
            _view.MasterMuteToggled -= _sound.ToggleMasterMuted;
            _view.MasterLevelChanged -= _sound.SetMasterLevel;
            _view.ChannelMuteToggled -= _sound.ToggleChannelMuted;
            _view.ChannelLevelChanged -= _sound.SetLevel;
            _view.SensitivityChanged -= _controls.SetMouseSensitivity;
            _view.InvertYToggled -= OnInvertYToggled;
            _view.FullscreenToggled -= OnFullscreenToggled;
            _view.FieldOfViewChanged -= _display.SetFieldOfView;
            _view.ShowFpsToggled -= OnShowFpsToggled;
            _sound.Changed -= Render;
            _controls.Changed -= Render;
            _display.Changed -= Render;
        }

        private void OnTabSelected(OptionsTab tab)
        {
            _tab = tab;
            Render();
        }

        private void OnReset()
        {
            switch (_tab)
            {
                case OptionsTab.Sound: _sound.ResetToDefaults(); break;
                case OptionsTab.Controls: _controls.ResetToDefaults(); break;
                case OptionsTab.Display: _display.ResetToDefaults(); break;
            }
        }

        private void OnLeaveAsked()
        {
            if (!CanLeave) return;
            _confirming = true;
            Render();
        }

        private void OnLeaveCancelled()
        {
            _confirming = false;
            Render();
        }

        private void OnLeaveConfirmed()
        {
            if (_confirming) LeaveRequested?.Invoke();
        }

        private void OnInvertYToggled() => _controls.SetInvertY(!_controls.InvertY);

        private void OnFullscreenToggled() => _fullscreen.SetFullscreen(!_fullscreen.IsFullscreen);

        private void OnShowFpsToggled() => _display.SetShowFps(!_display.ShowFps);

        private void Render()
        {
            _shownFullscreen = _fullscreen.IsFullscreen;
            var tutorial = _context == OptionsContext.Tutorial;
            _view.Render(new OptionsMenuState
            {
                IsOpen = IsOpen,
                Tab = _tab,
                Banner = !CanLeave ? null
                    : tutorial ? "The game keeps running. You can still take damage."
                    : "The match keeps running. You can still take damage.",
                MainLabel = CanLeave ? "RESUME" : "CLOSE",
                CanLeave = CanLeave,
                ConfirmOpen = _confirming,
                ConfirmTitle = tutorial ? "Leave the tutorial?" : "Leave the match?",
                ConfirmText = tutorial
                    ? "You go back to the lobby. Next time the tutorial starts from the beginning."
                    : "You go back to the lobby and lose your score in this match.",
                Master = Channel(_sound.MasterLevel, _sound.MasterMuted, _sound.MasterMuted),
                Music = Channel(SoundChannel.Music),
                Effects = Channel(SoundChannel.Effects),
                Ambience = Channel(SoundChannel.Ambience),
                Sensitivity = _controls.MouseSensitivity,
                SensitivityText = _controls.MouseSensitivity.ToString("0.0", CultureInfo.InvariantCulture) + "x",
                InvertY = _controls.InvertY,
                Fullscreen = _shownFullscreen,
                FieldOfView = _display.FieldOfView,
                FieldOfViewText = _display.FieldOfView + "\u00b0",
                ShowFps = _display.ShowFps
            });
        }

        private SoundChannelState Channel(SoundChannel channel) => Channel(_sound.GetLevel(channel),
            _sound.IsChannelMuted(channel), _sound.IsChannelEffectivelyMuted(channel));

        private static SoundChannelState Channel(int level, bool muted, bool dimmed) =>
            new SoundChannelState(level, muted, dimmed, dimmed ? "Off" : level + "%");
    }
}

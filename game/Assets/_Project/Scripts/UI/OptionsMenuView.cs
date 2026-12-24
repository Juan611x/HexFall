using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace HexFall.UI
{
    // Binds OptionsMenu.uxml, wherever it was cloned. While open it listens to the whole panel, so Esc and a
    // gamepad's cancel arrive even when nothing has the focus.
    public sealed class OptionsMenuView : IOptionsMenuView, IDisposable
    {
        private const string TabOnClass = "options__tab--on";
        private const string MutedClass = "options__mute--on";
        private const string OffClass = "options__channel--off";
        private const string SwitchOnClass = "options__switch--on";

        // Replaced by tests: the frame count does not advance in edit mode.
        internal Func<int> Frame = () => Time.frameCount;

        private readonly VisualElement _menu;
        private readonly VisualElement _panel;
        private readonly VisualElement _banner;
        private readonly Label _bannerText;
        private readonly Button _resume;
        private readonly Button _leave;
        private readonly Button[] _tabs;
        private readonly VisualElement[] _pages;
        private readonly Channel _master;
        private readonly Channel[] _channels;
        private readonly SliderParts _sensitivity;
        private readonly Label _sensitivityValue;
        private readonly Button _invert;
        private readonly Button _fullscreen;
        private readonly SliderParts _fieldOfView;
        private readonly Label _fieldOfViewValue;
        private readonly Button _showFps;
        private readonly VisualElement _confirm;
        private readonly Label _confirmTitle;
        private readonly Label _confirmText;
        private readonly Button _stay;
        private readonly FpsCounterElement _fps;

        private VisualElement _listeningTo;
        private int _backFrame = -1;
        private bool _open;
        private bool _confirming;

        public OptionsMenuView(VisualElement root)
        {
            _menu = root.Q<VisualElement>("options-menu");
            _panel = root.Q<VisualElement>("options-panel");
            _banner = root.Q<VisualElement>("options-banner");
            _bannerText = root.Q<Label>("options-banner-text");
            _resume = root.Q<Button>("options-resume");
            _leave = root.Q<Button>("options-leave");
            _tabs = new[]
            {
                root.Q<Button>("options-tab-sound"),
                root.Q<Button>("options-tab-controls"),
                root.Q<Button>("options-tab-display")
            };
            _pages = new[]
            {
                root.Q<VisualElement>("options-page-sound"),
                root.Q<VisualElement>("options-page-controls"),
                root.Q<VisualElement>("options-page-display")
            };
            _master = new Channel(root, "master", () => MasterMuteToggled?.Invoke(),
                level => MasterLevelChanged?.Invoke(level));
            _channels = new[]
            {
                BindChannel(root, "music", SoundChannel.Music),
                BindChannel(root, "effects", SoundChannel.Effects),
                BindChannel(root, "ambience", SoundChannel.Ambience)
            };
            _sensitivity = new SliderParts(root.Q<Slider>("options-sensitivity-slider"),
                ControlSettings.SensitivityStep, value => SensitivityChanged?.Invoke(value));
            _sensitivityValue = root.Q<Label>("options-sensitivity-value");
            _invert = root.Q<Button>("options-invert");
            _fullscreen = root.Q<Button>("options-fullscreen");
            _fieldOfView = new SliderParts(root.Q<Slider>("options-fov-slider"), 1f,
                value => FieldOfViewChanged?.Invoke(Mathf.RoundToInt(value)));
            _fieldOfViewValue = root.Q<Label>("options-fov-value");
            _showFps = root.Q<Button>("options-show-fps");
            _confirm = root.Q<VisualElement>("options-confirm");
            _confirmTitle = root.Q<Label>("options-confirm-title");
            _confirmText = root.Q<Label>("options-confirm-text");
            _stay = root.Q<Button>("options-stay");
            _fps = root.Q<FpsCounterElement>("options-fps");

            _tabs[0].clicked += () => TabSelected?.Invoke(OptionsTab.Sound);
            _tabs[1].clicked += () => TabSelected?.Invoke(OptionsTab.Controls);
            _tabs[2].clicked += () => TabSelected?.Invoke(OptionsTab.Display);
            _resume.clicked += () => ResumeRequested?.Invoke();
            _leave.clicked += () => LeaveAsked?.Invoke();
            _stay.clicked += () => LeaveCancelled?.Invoke();
            root.Q<Button>("options-confirm-leave").clicked += () => LeaveConfirmed?.Invoke();
            root.Q<Button>("options-reset").clicked += () => ResetRequested?.Invoke();
            _invert.clicked += () => InvertYToggled?.Invoke();
            _fullscreen.clicked += () => FullscreenToggled?.Invoke();
            _showFps.clicked += () => ShowFpsToggled?.Invoke();
        }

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

        public void Render(OptionsMenuState state)
        {
            _menu.SetVisible(state.IsOpen);
            _banner.SetVisible(state.Banner != null);
            _bannerText.text = state.Banner ?? string.Empty;
            _resume.text = state.MainLabel;
            _leave.SetVisible(state.CanLeave);
            for (var i = 0; i < _tabs.Length; i++)
            {
                _tabs[i].EnableInClassList(TabOnClass, i == (int)state.Tab);
                _pages[i].SetVisible(i == (int)state.Tab);
            }

            _master.Render(state.Master);
            _channels[0].Render(state.Music);
            _channels[1].Render(state.Effects);
            _channels[2].Render(state.Ambience);
            _sensitivity.Show(state.Sensitivity);
            _sensitivityValue.text = state.SensitivityText;
            RenderSwitch(_invert, state.InvertY);
            RenderSwitch(_fullscreen, state.Fullscreen);
            _fieldOfView.Show(state.FieldOfView);
            _fieldOfViewValue.text = state.FieldOfViewText;
            RenderSwitch(_showFps, state.ShowFps);
            _fps.SetVisible(state.ShowFps);

            _confirm.SetVisible(state.ConfirmOpen);
            _confirmTitle.text = state.ConfirmTitle;
            _confirmText.text = state.ConfirmText;
            _panel.SetEnabled(!state.ConfirmOpen);

            MoveFocus(state);
        }

        public void Tick(float deltaSeconds) => _fps.Tick(deltaSeconds);

        public void Dispose() => Listen(null);

        // Focus follows the menu in and out, so keyboard and gamepad act on what is on screen.
        private void MoveFocus(OptionsMenuState state)
        {
            var opened = state.IsOpen && !_open;
            var closed = !state.IsOpen && _open;
            var confirmChanged = state.ConfirmOpen != _confirming;
            _open = state.IsOpen;
            _confirming = state.ConfirmOpen;

            if (opened)
            {
                Listen(_menu.panel?.visualTree);
                // The press that opened the menu (Esc, in a game) is still on its way through the panel.
                _backFrame = Frame();
            }

            if (closed)
            {
                Listen(null);
                if (_menu.focusController?.focusedElement is VisualElement focused && _menu.Contains(focused))
                    focused.Blur();
                return;
            }

            if (!_open || (!opened && !confirmChanged)) return;
            if (_confirming) _stay.Focus();
            else _tabs[(int)state.Tab].Focus();
        }

        private void Listen(VisualElement target)
        {
            _listeningTo?.UnregisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            _listeningTo?.UnregisterCallback<NavigationCancelEvent>(OnCancel, TrickleDown.TrickleDown);
            _listeningTo = target;
            _listeningTo?.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            _listeningTo?.RegisterCallback<NavigationCancelEvent>(OnCancel, TrickleDown.TrickleDown);
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode != KeyCode.Escape) return;
            evt.StopPropagation();
            Back();
        }

        private void OnCancel(NavigationCancelEvent evt)
        {
            evt.StopPropagation();
            Back();
        }

        // One press of Esc raises a key event and a cancel event, which must not step back twice.
        private void Back()
        {
            var frame = Frame();
            if (frame == _backFrame) return;
            _backFrame = frame;
            BackRequested?.Invoke();
        }

        private Channel BindChannel(VisualElement root, string name, SoundChannel channel) => new Channel(root, name,
            () => ChannelMuteToggled?.Invoke(channel), level => ChannelLevelChanged?.Invoke(channel, level));

        private static void RenderSwitch(Button button, bool on)
        {
            button.EnableInClassList(SwitchOnClass, on);
            button.Q<Label>(className: "options__switch-text").text = on ? "On" : "Off";
        }

        private sealed class Channel
        {
            private readonly VisualElement _row;
            private readonly Button _mute;
            private readonly IconElement _icon;
            private readonly Label _value;
            private readonly SliderParts _slider;

            public Channel(VisualElement root, string name, Action muteToggled, Action<int> levelChanged)
            {
                var prefix = "options-" + name;
                _row = root.Q<VisualElement>(prefix);
                _mute = root.Q<Button>(prefix + "-mute");
                _icon = root.Q<IconElement>(prefix + "-mute-icon");
                _value = root.Q<Label>(prefix + "-value");
                _slider = new SliderParts(root.Q<Slider>(prefix + "-slider"), SoundSettings.LevelStep,
                    value => levelChanged(Mathf.RoundToInt(value)));
                _mute.clicked += muteToggled;
            }

            public void Render(SoundChannelState state)
            {
                _row.EnableInClassList(OffClass, state.Dimmed);
                _mute.EnableInClassList(MutedClass, state.Muted);
                _icon.kind = state.Muted ? IconKind.SpeakerOff : IconKind.Speaker;
                _value.text = state.ValueText;
                _slider.Show(state.Level);
            }
        }

        // A stepped slider with a filled track. The settings behind it ignore a value they already have, so a drag
        // within one step changes and saves nothing.
        private sealed class SliderParts
        {
            private readonly Slider _slider;
            private readonly float _step;
            private readonly VisualElement _fill;

            public SliderParts(Slider slider, float step, Action<float> changed)
            {
                _slider = slider;
                _step = step;
                // No page size: a click on the track jumps to the pointer instead of moving one page.
                _slider.pageSize = 0f;
                _fill = new VisualElement { pickingMode = PickingMode.Ignore };
                _fill.AddToClassList("options__fill");
                _slider.Q<VisualElement>(className: "unity-base-slider__tracker").Add(_fill);
                _slider.RegisterValueChangedCallback(evt =>
                {
                    var snapped = Mathf.Round(evt.newValue / _step) * _step;
                    Show(snapped);
                    changed(snapped);
                });
                _slider.RegisterCallback<NavigationMoveEvent>(OnMove, TrickleDown.TrickleDown);
            }

            // The slider's own key step is about 1% of its range, which snaps back to the same value.
            private void OnMove(NavigationMoveEvent evt)
            {
                if (evt.direction != NavigationMoveEvent.Direction.Left &&
                    evt.direction != NavigationMoveEvent.Direction.Right) return;
                evt.StopImmediatePropagation();
                _slider.focusController?.IgnoreEvent(evt);
                _slider.value += evt.direction == NavigationMoveEvent.Direction.Right ? _step : -_step;
            }

            public void Show(float value)
            {
                _slider.SetValueWithoutNotify(value);
                _fill.style.width = Length.Percent(Mathf.InverseLerp(_slider.lowValue, _slider.highValue, value) * 100f);
            }
        }
    }
}

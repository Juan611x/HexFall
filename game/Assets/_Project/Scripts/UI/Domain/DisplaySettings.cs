using System;

namespace HexFall.UI
{
    public readonly struct DisplaySettingsState
    {
        public DisplaySettingsState(int fieldOfView, bool showFps)
        {
            FieldOfView = fieldOfView;
            ShowFps = showFps;
        }

        public static DisplaySettingsState Default =>
            new DisplaySettingsState(DisplaySettings.DefaultFieldOfView, false);

        public int FieldOfView { get; }
        public bool ShowFps { get; }
    }

    // Fullscreen is not here on purpose: the menu always mirrors the real screen state.
    public sealed class DisplaySettings
    {
        public const int MinFieldOfView = 35;
        public const int MaxFieldOfView = 65;
        public const int DefaultFieldOfView = 40;

        public DisplaySettings() : this(DisplaySettingsState.Default)
        {
        }

        public DisplaySettings(DisplaySettingsState state)
        {
            FieldOfView = Clamp(state.FieldOfView);
            ShowFps = state.ShowFps;
        }

        public event Action Changed;

        public int FieldOfView { get; private set; }

        public bool ShowFps { get; private set; }

        public void SetFieldOfView(int degrees)
        {
            var clamped = Clamp(degrees);
            if (FieldOfView == clamped)
            {
                return;
            }

            FieldOfView = clamped;
            Changed?.Invoke();
        }

        public void SetShowFps(bool show)
        {
            if (ShowFps == show)
            {
                return;
            }

            ShowFps = show;
            Changed?.Invoke();
        }

        public void ResetToDefaults()
        {
            if (FieldOfView == DefaultFieldOfView && !ShowFps)
            {
                return;
            }

            FieldOfView = DefaultFieldOfView;
            ShowFps = false;
            Changed?.Invoke();
        }

        public DisplaySettingsState ToState() => new DisplaySettingsState(FieldOfView, ShowFps);

        private static int Clamp(int degrees) => Math.Max(MinFieldOfView, Math.Min(MaxFieldOfView, degrees));
    }
}

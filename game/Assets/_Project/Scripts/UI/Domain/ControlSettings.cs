using System;

namespace HexFall.UI
{
    public readonly struct ControlSettingsState
    {
        public ControlSettingsState(float mouseSensitivity, bool invertY)
        {
            MouseSensitivity = mouseSensitivity;
            InvertY = invertY;
        }

        public static ControlSettingsState Default =>
            new ControlSettingsState(ControlSettings.DefaultSensitivity, false);

        public float MouseSensitivity { get; }
        public bool InvertY { get; }
    }

    public sealed class ControlSettings
    {
        public const float MinSensitivity = 0.1f;
        public const float MaxSensitivity = 3f;
        public const float SensitivityStep = 0.1f;
        public const float DefaultSensitivity = 1f;

        private const int StepsPerUnit = 10;

        // Whole steps, so that stepping up and down never drifts.
        private int _sensitivitySteps;

        public ControlSettings() : this(ControlSettingsState.Default)
        {
        }

        public ControlSettings(ControlSettingsState state)
        {
            _sensitivitySteps = ToSteps(IsFinite(state.MouseSensitivity) ? state.MouseSensitivity : DefaultSensitivity);
            InvertY = state.InvertY;
        }

        public event Action Changed;

        public float MouseSensitivity => _sensitivitySteps / (float)StepsPerUnit;

        public bool InvertY { get; private set; }

        public void SetMouseSensitivity(float sensitivity)
        {
            if (!IsFinite(sensitivity))
            {
                return;
            }

            var steps = ToSteps(sensitivity);
            if (_sensitivitySteps == steps)
            {
                return;
            }

            _sensitivitySteps = steps;
            Changed?.Invoke();
        }

        public void SetInvertY(bool invert)
        {
            if (InvertY == invert)
            {
                return;
            }

            InvertY = invert;
            Changed?.Invoke();
        }

        public void ResetToDefaults()
        {
            var steps = ToSteps(DefaultSensitivity);
            if (_sensitivitySteps == steps && !InvertY)
            {
                return;
            }

            _sensitivitySteps = steps;
            InvertY = false;
            Changed?.Invoke();
        }

        public ControlSettingsState ToState() => new ControlSettingsState(MouseSensitivity, InvertY);

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static int ToSteps(float sensitivity)
        {
            var clamped = Math.Max(MinSensitivity, Math.Min(MaxSensitivity, sensitivity));
            return (int)Math.Round(clamped * (double)StepsPerUnit, MidpointRounding.AwayFromZero);
        }
    }
}

using UnityEngine;

namespace HexFall.UI
{
    // Values are validated by ControlSettings.
    public sealed class PlayerPrefsControlSettingsStore : IControlSettingsStore
    {
        private const string Prefix = "hexfall.controls.";
        private const string MouseSensitivityKey = Prefix + "mouse_sensitivity";
        private const string InvertYKey = Prefix + "invert_y";

        public ControlSettingsState Load() => new ControlSettingsState(
            PlayerPrefs.GetFloat(MouseSensitivityKey, ControlSettings.DefaultSensitivity),
            PlayerPrefs.GetInt(InvertYKey, 0) != 0);

        public void Save(ControlSettingsState state)
        {
            PlayerPrefs.SetFloat(MouseSensitivityKey, state.MouseSensitivity);
            PlayerPrefs.SetInt(InvertYKey, state.InvertY ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}

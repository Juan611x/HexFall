using UnityEngine;

namespace HexFall.UI
{
    // Values are validated by DisplaySettings.
    public sealed class PlayerPrefsDisplaySettingsStore : IDisplaySettingsStore
    {
        private const string Prefix = "hexfall.display.";
        private const string FieldOfViewKey = Prefix + "field_of_view";
        private const string ShowFpsKey = Prefix + "show_fps";

        public DisplaySettingsState Load() => new DisplaySettingsState(
            PlayerPrefs.GetInt(FieldOfViewKey, DisplaySettings.DefaultFieldOfView),
            PlayerPrefs.GetInt(ShowFpsKey, 0) != 0);

        public void Save(DisplaySettingsState state)
        {
            PlayerPrefs.SetInt(FieldOfViewKey, state.FieldOfView);
            PlayerPrefs.SetInt(ShowFpsKey, state.ShowFps ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}

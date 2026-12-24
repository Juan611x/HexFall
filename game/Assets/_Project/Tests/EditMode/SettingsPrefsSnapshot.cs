using System.Collections.Generic;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // Clears the settings keys for a test and gives the player's own values (or their absence) back afterwards.
    internal sealed class SettingsPrefsSnapshot
    {
        private static readonly string[] IntKeys =
        {
            "hexfall.sound.master_muted",
            "hexfall.sound.master_level",
            "hexfall.sound.music_level",
            "hexfall.sound.music_muted",
            "hexfall.sound.effects_level",
            "hexfall.sound.effects_muted",
            "hexfall.sound.ambience_level",
            "hexfall.sound.ambience_muted",
            "hexfall.controls.invert_y",
            "hexfall.display.field_of_view",
            "hexfall.display.show_fps"
        };

        private const string SensitivityKey = "hexfall.controls.mouse_sensitivity";

        private readonly Dictionary<string, int> _ints = new Dictionary<string, int>();
        private float? _sensitivity;

        public static SettingsPrefsSnapshot TakeAndClear()
        {
            var snapshot = new SettingsPrefsSnapshot();
            foreach (var key in IntKeys)
            {
                if (PlayerPrefs.HasKey(key))
                {
                    snapshot._ints[key] = PlayerPrefs.GetInt(key);
                }
            }

            if (PlayerPrefs.HasKey(SensitivityKey))
            {
                snapshot._sensitivity = PlayerPrefs.GetFloat(SensitivityKey);
            }

            Clear();
            return snapshot;
        }

        public void Restore()
        {
            Clear();
            foreach (var entry in _ints)
            {
                PlayerPrefs.SetInt(entry.Key, entry.Value);
            }

            if (_sensitivity.HasValue)
            {
                PlayerPrefs.SetFloat(SensitivityKey, _sensitivity.Value);
            }

            PlayerPrefs.Save();
        }

        private static void Clear()
        {
            foreach (var key in IntKeys)
            {
                PlayerPrefs.DeleteKey(key);
            }

            PlayerPrefs.DeleteKey(SensitivityKey);
        }
    }
}

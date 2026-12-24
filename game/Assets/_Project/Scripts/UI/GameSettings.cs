using UnityEngine;

namespace HexFall.UI
{
    // The one copy of the player's settings: every reader shares it, so a change applies live everywhere.
    public static class GameSettings
    {
        private static SoundSettings _sound;
        private static ControlSettings _controls;
        private static DisplaySettings _display;
        private static SoundSettingsSaver _soundSaver;
        private static ControlSettingsSaver _controlsSaver;
        private static DisplaySettingsSaver _displaySaver;

        public static SoundSettings Sound
        {
            get
            {
                if (_sound == null)
                {
                    var store = new PlayerPrefsSoundSettingsStore();
                    _sound = new SoundSettings(store.Load());
                    _soundSaver = new SoundSettingsSaver(_sound, store);
                }

                return _sound;
            }
        }

        public static ControlSettings Controls
        {
            get
            {
                if (_controls == null)
                {
                    var store = new PlayerPrefsControlSettingsStore();
                    _controls = new ControlSettings(store.Load());
                    _controlsSaver = new ControlSettingsSaver(_controls, store);
                }

                return _controls;
            }
        }

        public static DisplaySettings Display
        {
            get
            {
                if (_display == null)
                {
                    var store = new PlayerPrefsDisplaySettingsStore();
                    _display = new DisplaySettings(store.Load());
                    _displaySaver = new DisplaySettingsSaver(_display, store);
                }

                return _display;
            }
        }

        // Drops the instances so the next access loads PlayerPrefs again. Runs on every play session,
        // because statics survive it when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reload() => Replace(null, null, null);

        // Test seam: replaced instances are never written to PlayerPrefs; a null one is loaded on demand.
        internal static void Replace(SoundSettings sound, ControlSettings controls, DisplaySettings display)
        {
            _soundSaver?.Dispose();
            _controlsSaver?.Dispose();
            _displaySaver?.Dispose();
            _soundSaver = null;
            _controlsSaver = null;
            _displaySaver = null;
            _sound = sound;
            _controls = controls;
            _display = display;
        }
    }
}

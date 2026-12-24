using System;

namespace HexFall.UI
{
    public sealed class DisplaySettingsSaver : IDisposable
    {
        private readonly DisplaySettings _settings;
        private readonly IDisplaySettingsStore _store;

        public DisplaySettingsSaver(DisplaySettings settings, IDisplaySettingsStore store)
        {
            _settings = settings;
            _store = store;
            _settings.Changed += OnChanged;
        }

        public void Dispose() => _settings.Changed -= OnChanged;

        private void OnChanged() => _store.Save(_settings.ToState());
    }
}

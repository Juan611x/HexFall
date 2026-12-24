using System;

namespace HexFall.UI
{
    public sealed class ControlSettingsSaver : IDisposable
    {
        private readonly ControlSettings _settings;
        private readonly IControlSettingsStore _store;

        public ControlSettingsSaver(ControlSettings settings, IControlSettingsStore store)
        {
            _settings = settings;
            _store = store;
            _settings.Changed += OnChanged;
        }

        public void Dispose() => _settings.Changed -= OnChanged;

        private void OnChanged() => _store.Save(_settings.ToState());
    }
}

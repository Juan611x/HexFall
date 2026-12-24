namespace HexFall.UI
{
    public interface IDisplaySettingsStore
    {
        DisplaySettingsState Load();
        void Save(DisplaySettingsState state);
    }
}

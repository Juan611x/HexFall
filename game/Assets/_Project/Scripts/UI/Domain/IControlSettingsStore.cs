namespace HexFall.UI
{
    public interface IControlSettingsStore
    {
        ControlSettingsState Load();
        void Save(ControlSettingsState state);
    }
}

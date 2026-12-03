namespace HexFall.UI
{
    // What shows the local player's health and shield: the HUD, or a stand-in in tests.
    public interface IPlayerStatusView
    {
        void Show(PlayerStatus status);
    }
}

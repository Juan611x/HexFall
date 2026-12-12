namespace HexFall.UI
{
    // What the tutorial needs from the HUD to show the current step (PlayerHud implements it).
    public interface ITutorialPanelView
    {
        // Shows the panel with the step message and a progress bar filled to progress01 (clamped to 0..1).
        void Show(string message, float progress01);
        void Hide();
    }
}

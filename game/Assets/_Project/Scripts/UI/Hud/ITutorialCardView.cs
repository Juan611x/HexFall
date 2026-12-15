namespace HexFall.UI
{
    // What the tutorial needs from the HUD to show its step card (PlayerHud implements it).
    public interface ITutorialCardView
    {
        void ShowCard(TutorialCardModel card);
        void HideCard();
    }
}

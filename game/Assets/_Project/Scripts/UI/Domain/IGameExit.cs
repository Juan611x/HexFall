namespace HexFall.UI
{
    // UI-side port for leaving a running game (a match or the tutorial) for the lobby, implemented next to
    // the options menu that offers it.
    public interface IGameExit
    {
        // Loads the menu with the player still signed in. Asking again does nothing.
        void ReturnToLobby();
    }
}

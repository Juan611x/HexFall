using System;

namespace HexFall.UI
{
    // UI-side port for moving a player into a found match (implemented by the networking layer).
    public interface IMatchLauncher
    {
        // Leaves the menu and connects to the ticket's server. `failed` reports a problem that
        // leaves the player in the menu, with a message to show.
        void Launch(MatchTicket ticket, PlayerSession player, Action<string> failed);
    }
}

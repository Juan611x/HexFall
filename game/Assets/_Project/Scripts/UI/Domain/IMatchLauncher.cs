using System;

namespace HexFall.UI
{
    // UI-side port for moving a player into a found match (implemented by the networking layer).
    public interface IMatchLauncher
    {
        // Leaves the menu and connects to the ticket's server. `failed` reports a problem that
        // leaves the player in the menu, with a message to show.
        void Launch(MatchTicket ticket, PlayerSession player, Action<string> failed);

        // Abandons a launch that has not left the menu yet; a launch already under way into the match
        // is not interrupted. After a cancel `failed` is not called.
        void Cancel();
    }
}

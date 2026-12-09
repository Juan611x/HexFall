using System;

namespace HexFall.UI
{
    // Callback-shaped like IAuthService so a remote (HTTP) matchmaker can replace the local one.
    public interface IMatchmaker
    {
        // Looks for a match for the player. `done` runs at most once, and never after Cancel.
        void FindMatch(PlayerSession player, Action<MatchResult> done);
        // Abandons the running search; a pending `done` is dropped.
        void Cancel();
    }
}

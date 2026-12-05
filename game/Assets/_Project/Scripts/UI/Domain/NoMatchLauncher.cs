using System;

namespace HexFall.UI
{
    // Used when the build has no networking layer: the lobby returns to idle with a message.
    public sealed class NoMatchLauncher : IMatchLauncher
    {
        public const string Message = "Online play is not available in this build.";

        public void Launch(MatchTicket ticket, PlayerSession player, Action<string> failed)
        {
            UnityEngine.Debug.LogWarning("Match launch requested but no IMatchLauncher is installed.");
            failed(Message);
        }

        public void Cancel() { }
    }
}

using System;

namespace HexFall.Net
{
    // Where a match is in its life. Waiting: not enough players yet; Running: the match is on.
    public enum MatchPhase : byte
    {
        Waiting = 0,
        Running = 1,
    }

    // When the match moves between phases. Free of Unity so it can be tested. A running match that loses players
    // keeps running, and a player who joins it simply plays; only when nobody is left does it go back to Waiting, so
    // the next group starts a clean match (ending a match on its own is a later layer).
    public static class MatchPhaseRules
    {
        // Connected players needed to start a match.
        public const int DefaultMinimumPlayers = 2;

        public static MatchPhase Next(MatchPhase current, int connectedPlayers, int minimumPlayers)
        {
            if (current == MatchPhase.Running) return connectedPlayers <= 0 ? MatchPhase.Waiting : MatchPhase.Running;
            return connectedPlayers >= Math.Max(1, minimumPlayers) ? MatchPhase.Running : MatchPhase.Waiting;
        }

        // Casting, parrying and collecting pickups wait for the match; moving does not.
        public static bool AllowsPlay(MatchPhase phase)
        {
            return phase == MatchPhase.Running;
        }
    }
}

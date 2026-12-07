using System;

namespace HexFall.Net
{
    // Where a match is in its life. Waiting: not enough players yet; Running: the match is on.
    public enum MatchPhase : byte
    {
        Waiting = 0,
        Running = 1,
    }

    // When the match moves between phases. Free of Unity so it can be tested. There is no way back to Waiting
    // here: a match that loses players keeps running (ending a match is a later layer), and a player who joins a
    // running match simply plays.
    public static class MatchPhaseRules
    {
        // Connected players needed to start a match.
        public const int DefaultMinimumPlayers = 2;

        public static MatchPhase Next(MatchPhase current, int connectedPlayers, int minimumPlayers)
        {
            if (current == MatchPhase.Running) return MatchPhase.Running;
            return connectedPlayers >= Math.Max(1, minimumPlayers) ? MatchPhase.Running : MatchPhase.Waiting;
        }

        // Casting, parrying and collecting pickups wait for the match; moving does not.
        public static bool AllowsPlay(MatchPhase phase)
        {
            return phase == MatchPhase.Running;
        }
    }
}

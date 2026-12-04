using HexFall.Player.Server;

namespace HexFall.Net
{
    // The words of the match HUD, kept apart from the drawing so they are testable.
    public static class MatchText
    {
        public static string PlayerLabel(ulong clientId) => "P" + clientId;

        public static string Standing(int rank, ulong clientId, int kills, int deaths, bool isYou) =>
            $"{rank}. {PlayerLabel(clientId)}{(isYou ? " (you)" : string.Empty)}  {kills} kills  {deaths} deaths";

        // `attackerClient` is ScoreBoard.EnvironmentId when no player is behind the elimination.
        public static string Elimination(ulong attackerClient, ulong victimClient, ulong localClient)
        {
            var victimIsYou = victimClient == localClient;
            if (attackerClient == ScoreBoard.EnvironmentId)
                return victimIsYou ? "You were eliminated" : PlayerLabel(victimClient) + " was eliminated";
            if (attackerClient == victimClient)
                return victimIsYou ? "You eliminated yourself" : PlayerLabel(victimClient) + " eliminated themselves";
            var attacker = attackerClient == localClient ? "You" : PlayerLabel(attackerClient);
            var victim = victimIsYou ? "you" : PlayerLabel(victimClient);
            return $"{attacker} eliminated {victim}";
        }
    }
}

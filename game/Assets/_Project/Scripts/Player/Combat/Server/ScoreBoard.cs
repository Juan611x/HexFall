using System.Collections.Generic;

namespace HexFall.Player.Server
{
    public readonly struct ScoreEntry
    {
        public readonly ulong PlayerId;
        public readonly int Kills;
        public readonly int Deaths;

        public ScoreEntry(ulong playerId, int kills, int deaths)
        {
            PlayerId = playerId;
            Kills = kills;
            Deaths = deaths;
        }
    }

    // Kills and deaths per player id. Rules: every elimination is a death for the victim; the attacker gets a
    // kill only when it is another player. A self-elimination and an environment kill (EnvironmentId as the
    // attacker) therefore add a death and no kill, so there is no reward for suicide and no penalty beyond the death.
    public sealed class ScoreBoard
    {
        // The attacker id for deaths with no player behind them (a fall, a hazard).
        public const ulong EnvironmentId = ulong.MaxValue;

        private readonly Dictionary<ulong, int> _kills = new Dictionary<ulong, int>();
        private readonly Dictionary<ulong, int> _deaths = new Dictionary<ulong, int>();

        public void Register(ulong playerId)
        {
            if (!_kills.ContainsKey(playerId)) _kills[playerId] = 0;
            if (!_deaths.ContainsKey(playerId)) _deaths[playerId] = 0;
        }

        public bool Contains(ulong playerId) => _kills.ContainsKey(playerId);

        // A player who left: its entry goes, kills it gave to others stay with them.
        public void Remove(ulong playerId)
        {
            _kills.Remove(playerId);
            _deaths.Remove(playerId);
        }

        public int KillsOf(ulong playerId) => _kills.TryGetValue(playerId, out var n) ? n : 0;

        public int DeathsOf(ulong playerId) => _deaths.TryGetValue(playerId, out var n) ? n : 0;

        public void RecordElimination(ulong attacker, ulong victim)
        {
            Register(victim);
            _deaths[victim]++;
            if (attacker == EnvironmentId || attacker == victim) return;
            Register(attacker);
            _kills[attacker]++;
        }

        // Zeroes every score and keeps the registered players.
        public void Reset()
        {
            foreach (var id in new List<ulong>(_kills.Keys)) _kills[id] = 0;
            foreach (var id in new List<ulong>(_deaths.Keys)) _deaths[id] = 0;
        }

        // Most kills first, then fewer deaths, then the lower id.
        public IReadOnlyList<ScoreEntry> Standings()
        {
            var list = new List<ScoreEntry>(_kills.Count);
            foreach (var pair in _kills) list.Add(new ScoreEntry(pair.Key, pair.Value, DeathsOf(pair.Key)));
            Sort(list);
            return list;
        }

        // The standings order for any list of entries (the HUD ranks the replicated scores with it).
        public static void Sort(List<ScoreEntry> entries) => entries.Sort(Rank);

        private static int Rank(ScoreEntry a, ScoreEntry b)
        {
            if (a.Kills != b.Kills) return b.Kills.CompareTo(a.Kills);
            if (a.Deaths != b.Deaths) return a.Deaths.CompareTo(b.Deaths);
            return a.PlayerId.CompareTo(b.PlayerId);
        }
    }
}

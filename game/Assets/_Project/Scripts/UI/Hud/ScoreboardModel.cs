using System;
using System.Collections.Generic;

namespace HexFall.UI
{
    // What the scoreboard needs to know about one player.
    public readonly struct ScoreInput
    {
        public readonly string Name;
        public readonly int Kills;
        public readonly int Deaths;
        public readonly bool IsLocal;

        public ScoreInput(string name, int kills, int deaths, bool isLocal)
        {
            Name = name;
            Kills = kills;
            Deaths = deaths;
            IsLocal = isLocal;
        }
    }

    // One ranked line of the scoreboard.
    public readonly struct ScoreRow : IEquatable<ScoreRow>
    {
        public readonly int Rank;
        public readonly string Name;
        public readonly int Kills;
        public readonly int Deaths;
        public readonly int Score;
        public readonly bool IsLocal;

        public ScoreRow(int rank, string name, int kills, int deaths, int score, bool isLocal)
        {
            Rank = rank;
            Name = name;
            Kills = kills;
            Deaths = deaths;
            Score = score;
            IsLocal = isLocal;
        }

        public bool Equals(ScoreRow other) =>
            Rank == other.Rank && Name == other.Name && Kills == other.Kills && Deaths == other.Deaths
            && Score == other.Score && IsLocal == other.IsLocal;

        public override bool Equals(object obj) => obj is ScoreRow other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Rank, Name, Kills, Deaths, Score, IsLocal);
    }

    // The scoring rule and the standings order. Score = kills x PointsPerElimination (the one tunable); a self or
    // environment elimination is no kill, so it gives no points, and there is no penalty for a death.
    public static class ScoreboardModel
    {
        public const int PointsPerElimination = 100;

        public static readonly string Footer =
            PointsPerElimination + " points per elimination · release TAB to close";

        public static int ScoreOf(int kills) => kills * PointsPerElimination;

        // Score descending, then fewer deaths, then name; the local player's name gets "(you)".
        public static List<ScoreRow> Build(IEnumerable<ScoreInput> inputs, List<ScoreRow> into = null)
        {
            var list = new List<ScoreInput>(inputs);
            list.Sort((a, b) =>
            {
                var byScore = ScoreOf(b.Kills).CompareTo(ScoreOf(a.Kills));
                if (byScore != 0) return byScore;
                var byDeaths = a.Deaths.CompareTo(b.Deaths);
                return byDeaths != 0 ? byDeaths : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            var rows = into ?? new List<ScoreRow>(list.Count);
            rows.Clear();
            for (var i = 0; i < list.Count; i++)
            {
                var input = list[i];
                rows.Add(new ScoreRow(i + 1, input.IsLocal ? input.Name + " (you)" : input.Name, input.Kills, input.Deaths,
                    ScoreOf(input.Kills), input.IsLocal));
            }
            return rows;
        }
    }
}

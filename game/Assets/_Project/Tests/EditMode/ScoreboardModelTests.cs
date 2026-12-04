using System.Collections.Generic;
using HexFall.Player.Server;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class ScoreboardModelTests
    {
        private static List<ScoreRow> Build(params ScoreInput[] inputs) => ScoreboardModel.Build(inputs);

        [Test]
        public void The_score_is_the_kills_times_one_hundred()
        {
            Assert.AreEqual(100, ScoreboardModel.PointsPerElimination);
            Assert.AreEqual(0, ScoreboardModel.ScoreOf(0));
            Assert.AreEqual(300, ScoreboardModel.ScoreOf(3));
        }

        [Test]
        public void Rows_are_sorted_by_score_then_fewer_deaths_then_name()
        {
            var rows = Build(
                new ScoreInput("Zed", 1, 0, false),
                new ScoreInput("Ana", 3, 5, false),
                new ScoreInput("Bo", 3, 2, false),
                new ScoreInput("Cy", 1, 0, false));

            Assert.AreEqual("Bo", rows[0].Name, "most kills, fewer deaths");
            Assert.AreEqual("Ana", rows[1].Name);
            Assert.AreEqual("Cy", rows[2].Name, "tie on score and deaths: by name");
            Assert.AreEqual("Zed", rows[3].Name);
            for (var i = 0; i < rows.Count; i++) Assert.AreEqual(i + 1, rows[i].Rank);
        }

        [Test]
        public void A_row_carries_kills_deaths_and_score()
        {
            var row = Build(new ScoreInput("Ana", 4, 2, false))[0];

            Assert.AreEqual(4, row.Kills);
            Assert.AreEqual(2, row.Deaths);
            Assert.AreEqual(400, row.Score);
        }

        [Test]
        public void The_local_row_is_marked_and_named_with_you()
        {
            var rows = Build(new ScoreInput("Ana", 0, 0, false), new ScoreInput("Me", 1, 0, true));

            Assert.IsTrue(rows[0].IsLocal);
            Assert.AreEqual("Me (you)", rows[0].Name);
            Assert.IsFalse(rows[1].IsLocal);
            Assert.AreEqual("Ana", rows[1].Name);
        }

        [Test]
        public void No_players_make_no_rows()
        {
            Assert.AreEqual(0, Build().Count);
        }

        [Test]
        public void Self_and_environment_eliminations_give_no_points_and_no_penalty()
        {
            var board = new ScoreBoard();
            board.Register(1ul);
            board.Register(2ul);
            board.RecordElimination(1ul, 1ul);
            board.RecordElimination(ScoreBoard.EnvironmentId, 2ul);
            board.RecordElimination(2ul, 1ul);

            Assert.AreEqual(0, ScoreboardModel.ScoreOf(board.KillsOf(1ul)), "suicide scores nothing");
            Assert.AreEqual(ScoreboardModel.PointsPerElimination, ScoreboardModel.ScoreOf(board.KillsOf(2ul)), "only the real kill scored");
            Assert.AreEqual(2, board.DeathsOf(1ul), "the deaths are still counted");
            Assert.AreEqual(1, board.DeathsOf(2ul), "the environment death is a death and nothing more");
        }

        [Test]
        public void The_footer_names_the_points_and_the_key()
        {
            StringAssert.Contains("100 points per elimination", ScoreboardModel.Footer);
            StringAssert.Contains("release TAB to close", ScoreboardModel.Footer);
        }
    }
}

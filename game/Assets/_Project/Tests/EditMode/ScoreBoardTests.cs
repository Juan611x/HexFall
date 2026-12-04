using HexFall.Player.Server;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // Kills and deaths per player id. Rule: a kill counts only for a player who eliminated someone else;
    // a self-elimination or an environment kill adds a death and no kill.
    public class ScoreBoardTests
    {
        [Test]
        public void An_unknown_player_scores_zero()
        {
            var board = new ScoreBoard();
            Assert.AreEqual(0, board.KillsOf(1ul));
            Assert.AreEqual(0, board.DeathsOf(1ul));
        }

        [Test]
        public void An_elimination_gives_the_attacker_a_kill_and_the_victim_a_death()
        {
            var board = new ScoreBoard();
            board.RecordElimination(1ul, 2ul);
            Assert.AreEqual(1, board.KillsOf(1ul));
            Assert.AreEqual(0, board.DeathsOf(1ul));
            Assert.AreEqual(0, board.KillsOf(2ul));
            Assert.AreEqual(1, board.DeathsOf(2ul));
        }

        [Test]
        public void A_self_elimination_is_a_death_and_no_kill()
        {
            var board = new ScoreBoard();
            board.RecordElimination(3ul, 3ul);
            Assert.AreEqual(0, board.KillsOf(3ul));
            Assert.AreEqual(1, board.DeathsOf(3ul));
        }

        [Test]
        public void An_environment_kill_is_a_death_and_credits_nobody()
        {
            var board = new ScoreBoard();
            board.RecordElimination(ScoreBoard.EnvironmentId, 4ul);
            Assert.AreEqual(1, board.DeathsOf(4ul));
            Assert.AreEqual(0, board.KillsOf(ScoreBoard.EnvironmentId));
            Assert.AreEqual(1, board.Standings().Count);
        }

        [Test]
        public void Standings_rank_by_kills_then_fewer_deaths_then_id()
        {
            var board = new ScoreBoard();
            board.Register(5ul);
            board.RecordElimination(2ul, 1ul);
            board.RecordElimination(2ul, 3ul);
            board.RecordElimination(4ul, 1ul);
            board.RecordElimination(3ul, 4ul);

            var s = board.Standings();
            Assert.AreEqual(2ul, s[0].PlayerId);
            Assert.AreEqual(2, s[0].Kills);
            // 3 and 4 both have 1 kill; 4 died once, 3 died once -> by id.
            Assert.AreEqual(3ul, s[1].PlayerId);
            Assert.AreEqual(4ul, s[2].PlayerId);
            // 5 and 1: 0 kills; 5 has no deaths, 1 has two.
            Assert.AreEqual(5ul, s[3].PlayerId);
            Assert.AreEqual(1ul, s[4].PlayerId);
        }

        [Test]
        public void Reset_clears_every_score_but_keeps_registered_players()
        {
            var board = new ScoreBoard();
            board.RecordElimination(1ul, 2ul);
            board.Reset();
            Assert.AreEqual(0, board.KillsOf(1ul));
            Assert.AreEqual(2, board.Standings().Count);
        }
    }
}

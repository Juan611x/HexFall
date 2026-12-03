using HexFall.Net;
using HexFall.Player.Server;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class MatchTextTests
    {
        [Test]
        public void A_player_is_labelled_by_client_id()
        {
            Assert.AreEqual("P3", MatchText.PlayerLabel(3ul));
        }

        [Test]
        public void A_standing_line_has_rank_label_kills_and_deaths_and_marks_you()
        {
            Assert.AreEqual("1. P2  4 kills  1 deaths", MatchText.Standing(1, 2ul, 4, 1, false));
            Assert.AreEqual("2. P5 (you)  0 kills  3 deaths", MatchText.Standing(2, 5ul, 0, 3, true));
        }

        [Test]
        public void An_elimination_reads_attacker_then_victim_and_says_you_for_the_local_player()
        {
            Assert.AreEqual("P1 eliminated P2", MatchText.Elimination(1ul, 2ul, 7ul));
            Assert.AreEqual("You eliminated P2", MatchText.Elimination(1ul, 2ul, 1ul));
            Assert.AreEqual("P1 eliminated you", MatchText.Elimination(1ul, 2ul, 2ul));
        }

        [Test]
        public void A_self_or_environment_elimination_names_no_killer()
        {
            Assert.AreEqual("P2 eliminated themselves", MatchText.Elimination(2ul, 2ul, 7ul));
            Assert.AreEqual("You eliminated yourself", MatchText.Elimination(2ul, 2ul, 2ul));
            Assert.AreEqual("P2 was eliminated", MatchText.Elimination(ScoreBoard.EnvironmentId, 2ul, 7ul));
            Assert.AreEqual("You were eliminated", MatchText.Elimination(ScoreBoard.EnvironmentId, 2ul, 2ul));
        }
    }
}

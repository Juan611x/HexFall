using HexFall.Net;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class MatchPhaseRulesTests
    {
        private const int Minimum = MatchPhaseRules.DefaultMinimumPlayers;

        [Test]
        public void The_default_minimum_is_two_players()
        {
            Assert.AreEqual(2, MatchPhaseRules.DefaultMinimumPlayers);
        }

        [TestCase(0)]
        [TestCase(1)]
        public void Waiting_stays_waiting_below_the_minimum(int players)
        {
            Assert.AreEqual(MatchPhase.Waiting, MatchPhaseRules.Next(MatchPhase.Waiting, players, Minimum));
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(8)]
        public void Waiting_becomes_running_at_the_minimum_or_more(int players)
        {
            Assert.AreEqual(MatchPhase.Running, MatchPhaseRules.Next(MatchPhase.Waiting, players, Minimum));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(5)]
        public void A_running_match_keeps_running_while_anyone_is_connected(int players)
        {
            Assert.AreEqual(MatchPhase.Running, MatchPhaseRules.Next(MatchPhase.Running, players, Minimum));
        }

        [Test]
        public void A_running_match_with_nobody_left_goes_back_to_waiting()
        {
            Assert.AreEqual(MatchPhase.Waiting, MatchPhaseRules.Next(MatchPhase.Running, 0, Minimum));
        }

        [Test]
        public void A_minimum_below_one_still_needs_a_player()
        {
            Assert.AreEqual(MatchPhase.Waiting, MatchPhaseRules.Next(MatchPhase.Waiting, 0, 0));
            Assert.AreEqual(MatchPhase.Running, MatchPhaseRules.Next(MatchPhase.Waiting, 1, 0));
            Assert.AreEqual(MatchPhase.Running, MatchPhaseRules.Next(MatchPhase.Waiting, 1, -4));
        }

        [Test]
        public void Only_a_running_match_allows_play()
        {
            Assert.IsFalse(MatchPhaseRules.AllowsPlay(MatchPhase.Waiting));
            Assert.IsTrue(MatchPhaseRules.AllowsPlay(MatchPhase.Running));
        }
    }
}

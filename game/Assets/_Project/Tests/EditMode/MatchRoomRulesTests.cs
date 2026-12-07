using HexFall.Net;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class MatchRoomRulesTests
    {
        private const int Minimum = 2;

        [TestCase(0)]
        [TestCase(1)]
        public void A_waiting_room_below_the_minimum_does_nothing(int players)
        {
            Assert.AreEqual(MatchRoomStep.None, MatchRoomRules.Next(MatchRoomState.Waiting, players, Minimum));
        }

        [TestCase(2)]
        [TestCase(7)]
        public void A_waiting_room_with_enough_players_starts_the_match(int players)
        {
            Assert.AreEqual(MatchRoomStep.StartMatch, MatchRoomRules.Next(MatchRoomState.Waiting, players, Minimum));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(3)]
        public void A_match_that_is_starting_waits_for_the_arena_whatever_the_count(int players)
        {
            Assert.AreEqual(MatchRoomStep.None, MatchRoomRules.Next(MatchRoomState.Starting, players, Minimum));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(6)]
        public void A_running_match_goes_on_while_anyone_is_connected(int players)
        {
            Assert.AreEqual(MatchRoomStep.None, MatchRoomRules.Next(MatchRoomState.Running, players, Minimum));
        }

        [Test]
        public void An_emptied_running_match_returns_to_the_waiting_room()
        {
            Assert.AreEqual(MatchRoomStep.ReturnToWaiting, MatchRoomRules.Next(MatchRoomState.Running, 0, Minimum));
        }

        [TestCase(0)]
        [TestCase(5)]
        public void A_room_that_is_closing_waits_for_the_waiting_scene(int players)
        {
            Assert.AreEqual(MatchRoomStep.None, MatchRoomRules.Next(MatchRoomState.Closing, players, Minimum));
        }

        [Test]
        public void A_minimum_below_one_still_needs_a_player()
        {
            Assert.AreEqual(MatchRoomStep.None, MatchRoomRules.Next(MatchRoomState.Waiting, 0, 0));
            Assert.AreEqual(MatchRoomStep.StartMatch, MatchRoomRules.Next(MatchRoomState.Waiting, 1, -3));
        }

        // A client that connects while the room is waiting keeps its menu; one that connects once the arena is the
        // server's scene goes straight into it.
        [Test]
        public void Clients_stay_where_they_are_in_the_waiting_room_and_join_the_arena_otherwise()
        {
            Assert.IsFalse(MatchRoomRules.ClientsJoinArena(MatchRoomState.Waiting));
            Assert.IsFalse(MatchRoomRules.ClientsJoinArena(MatchRoomState.Closing));
            Assert.IsTrue(MatchRoomRules.ClientsJoinArena(MatchRoomState.Starting));
            Assert.IsTrue(MatchRoomRules.ClientsJoinArena(MatchRoomState.Running));
        }

        [Test]
        public void The_scene_names_are_the_ones_in_the_build()
        {
            Assert.AreEqual("NetworkSandbox", MatchScenes.Arena);
            Assert.AreEqual("MatchServer", MatchScenes.Waiting);
        }
    }
}

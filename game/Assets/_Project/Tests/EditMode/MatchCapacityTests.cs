using HexFall.Net;
using HexFall.Player;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // DD-027: a match holds six wizards, one per suit color; a seventh connection is refused with "match full".
    public class MatchCapacityTests
    {
        private const string ManagerPrefabPath = "Assets/_Project/Prefabs/Net/NetworkManager.prefab";

        [Test]
        public void AMatchHoldsAsManyPlayersAsThereAreWizardColors()
        {
            Assert.AreEqual(6, MatchCapacity.MaxPlayers);
            Assert.AreEqual(WizardColorAssigner.MaxPlayers, MatchCapacity.MaxPlayers);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(5)]
        public void ThereIsRoomBelowTheLimit(int occupied) => Assert.IsTrue(MatchCapacity.HasRoom(occupied));

        [TestCase(6)]
        [TestCase(7)]
        [TestCase(20)]
        public void ThereIsNoRoomAtOrAboveTheLimit(int occupied) => Assert.IsFalse(MatchCapacity.HasRoom(occupied));

        [Test]
        public void AClientApprovedButNotYetConnectedStillTakesASeat()
        {
            var occupied = MatchCapacity.Occupied(new ulong[] { 1, 2, 3 }, new ulong[] { 4, 5 });
            Assert.AreEqual(5, occupied);
        }

        [Test]
        public void AClientThatIsBothApprovedAndConnectedCountsOnce()
        {
            Assert.AreEqual(3, MatchCapacity.Occupied(new ulong[] { 1, 2, 3 }, new ulong[] { 3 }));
        }

        [Test]
        public void NobodyOccupiesNothing() => Assert.AreEqual(0, MatchCapacity.Occupied(null, null));

        [Test]
        public void TheFullReasonIsShownToThePlayerAsAReadableMessage()
        {
            Assert.AreEqual("The match is full. Try again later.", MatchCapacity.MessageFor(MatchCapacity.FullReason));
        }

        [Test]
        public void AnotherReasonIsShownAsItIs()
        {
            Assert.AreEqual("The match was starting; try again.", MatchCapacity.MessageFor("The match was starting; try again."));
            Assert.AreEqual(string.Empty, MatchCapacity.MessageFor(null));
        }

        [Test]
        public void ASeatBelowTheLimitIsApprovedAndKeepsThePlayerObject()
        {
            var response = new NetworkManager.ConnectionApprovalResponse();
            MatchApproval.Respond(response, 5, 5, true);
            Assert.IsTrue(response.Approved);
            Assert.IsTrue(response.CreatePlayerObject);
            Assert.IsFalse(response.Pending);
        }

        [Test]
        public void TheRoomWithoutAPlayerPrefabApprovesWithoutAPlayerObject()
        {
            var response = new NetworkManager.ConnectionApprovalResponse();
            MatchApproval.Respond(response, 5, 0, false);
            Assert.IsTrue(response.Approved);
            Assert.IsFalse(response.CreatePlayerObject);
        }

        [Test]
        public void ASeventhClientIsRefusedWithTheFullReason()
        {
            var response = new NetworkManager.ConnectionApprovalResponse();
            MatchApproval.Respond(response, 7, MatchCapacity.MaxPlayers, true);
            Assert.IsFalse(response.Approved);
            Assert.IsFalse(response.CreatePlayerObject);
            Assert.AreEqual(MatchCapacity.FullReason, response.Reason);
        }

        [Test]
        public void TheHostIsNeverRefused()
        {
            var response = new NetworkManager.ConnectionApprovalResponse();
            MatchApproval.Respond(response, NetworkManager.ServerClientId, MatchCapacity.MaxPlayers, true);
            Assert.IsTrue(response.Approved);
        }

        // The approval flag is part of the config hash the server compares, so the client and the server (both made
        // from this prefab) must agree on it.
        [Test]
        public void TheShippedManagerEnablesConnectionApproval()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ManagerPrefabPath);
            Assert.IsTrue(prefab.GetComponent<NetworkManager>().NetworkConfig.ConnectionApproval);
        }
    }
}

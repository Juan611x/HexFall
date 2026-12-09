using HexFall.Net;
using NUnit.Framework;
using Unity.Netcode;

namespace HexFall.UI.Tests
{
    // The real seat count behind the match-full rule: connected clients plus the ones approved but not yet connected,
    // pruned against Netcode's pending list. These feed the ids the NetworkManager would, with no manager involved.
    public class SeatLedgerTests
    {
        private static readonly ulong[] None = new ulong[0];

        private static ulong[] Ids(int count, ulong first = 0)
        {
            var ids = new ulong[count];
            for (var i = 0; i < count; i++) ids[i] = first + (ulong)i;
            return ids;
        }

        // Runs the approval decision exactly as the callback does and returns the response.
        private static NetworkManager.ConnectionApprovalResponse Ask(SeatLedger ledger, ulong clientId, ulong[] connected, ulong[] pending)
        {
            var response = new NetworkManager.ConnectionApprovalResponse();
            MatchApproval.Respond(response, clientId, ledger, connected, pending, true);
            return response;
        }

        [Test]
        public void SixConnectedClientsFillTheMatch()
        {
            var ledger = new SeatLedger();
            var response = Ask(ledger, 99, Ids(6), new ulong[] { 99 });
            Assert.IsFalse(response.Approved);
            Assert.AreEqual(MatchCapacity.FullReason, response.Reason);
            Assert.IsFalse(response.CreatePlayerObject);
        }

        [Test]
        public void FiveConnectedAndOneApprovedPendingRefuseTheNext()
        {
            var ledger = new SeatLedger();
            var connected = Ids(5);
            Assert.IsTrue(Ask(ledger, 50, connected, new ulong[] { 50 }).Approved, "the sixth takes the last seat");

            var next = Ask(ledger, 51, connected, new ulong[] { 50, 51 });
            Assert.IsFalse(next.Approved, "the approved one has not connected yet but still holds its seat");
            Assert.AreEqual(MatchCapacity.FullReason, next.Reason);
        }

        [Test]
        public void TwoRequestsInTheSameTickCannotBothTakeTheLastSeat()
        {
            var ledger = new SeatLedger();
            var connected = Ids(5);
            var pending = new ulong[] { 50, 51 };

            var first = Ask(ledger, 50, connected, pending);
            var second = Ask(ledger, 51, connected, pending);

            Assert.IsTrue(first.Approved);
            Assert.IsFalse(second.Approved);
            Assert.AreEqual(MatchCapacity.FullReason, second.Reason);
        }

        [Test]
        public void AnApprovedClientThatThenConnectsIsCountedOnce()
        {
            var ledger = new SeatLedger();
            var five = Ids(5);
            Assert.IsTrue(Ask(ledger, 50, five, new ulong[] { 50 }).Approved);

            // Netcode moves it from the pending to the connected ids; the ledger still remembers the approval.
            var six = new ulong[] { 0, 1, 2, 3, 4, 50 };
            Assert.AreEqual(6, ledger.Occupied(six, None), "counted once, not twice");
            Assert.IsFalse(Ask(ledger, 60, six, new ulong[] { 60 }).Approved, "the match is full at six");
        }

        [Test]
        public void AnApprovedClientThatVanishesFromPendingFreesItsSeat()
        {
            var ledger = new SeatLedger();
            var connected = Ids(5);
            Assert.IsTrue(Ask(ledger, 50, connected, new ulong[] { 50 }).Approved);
            Assert.AreEqual(6, ledger.Occupied(connected, new ulong[] { 50 }));

            // It timed out or dropped before connecting: it is neither pending nor connected any more.
            Assert.AreEqual(5, ledger.Occupied(connected, None), "no seat leaks");
            Assert.IsTrue(Ask(ledger, 61, connected, new ulong[] { 61 }).Approved, "the freed seat can be taken");
        }

        [Test]
        public void AnApprovalIsReleasedOnceTheClientConnectsAndLeavesAgain()
        {
            var ledger = new SeatLedger();
            var connected = Ids(5);
            Assert.IsTrue(Ask(ledger, 50, connected, new ulong[] { 50 }).Approved);

            Assert.AreEqual(6, ledger.Occupied(new ulong[] { 0, 1, 2, 3, 4, 50 }, None));
            Assert.AreEqual(5, ledger.Occupied(connected, None), "it left: only the five remain");
        }

        [Test]
        public void TheHostIsNeverRefusedAndTakesNoApprovalSeat()
        {
            var ledger = new SeatLedger();
            var response = Ask(ledger, NetworkManager.ServerClientId, Ids(6, 100), new ulong[] { NetworkManager.ServerClientId });
            Assert.IsTrue(response.Approved);
            Assert.AreEqual(0, ledger.Occupied(None, None), "the host is counted through the connected ids, not the ledger");
        }

        [Test]
        public void ARefusedClientDoesNotHoldASeat()
        {
            var ledger = new SeatLedger();
            Assert.IsFalse(Ask(ledger, 70, Ids(6), new ulong[] { 70 }).Approved);
            Assert.AreEqual(5, ledger.Occupied(Ids(5), new ulong[] { 70 }));
        }
    }
}

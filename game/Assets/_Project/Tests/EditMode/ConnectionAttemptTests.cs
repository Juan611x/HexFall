using HexFall.Net;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class ConnectionAttemptTests
    {
        private ConnectionAttempt _attempt;

        [SetUp]
        public void SetUp() => _attempt = new ConnectionAttempt(10f);

        [Test]
        public void StartsWithoutAnOutcome()
        {
            Assert.AreEqual(ConnectionOutcome.None, _attempt.Outcome);
            Assert.IsFalse(_attempt.IsApproved);
        }

        [Test]
        public void ADisconnectBeforeApprovalIsAFailedConnection()
        {
            _attempt.OnDisconnected("");
            Assert.AreEqual(ConnectionOutcome.ConnectFailed, _attempt.Outcome);
            Assert.AreEqual(ConnectionAttempt.UnreachableMessage, _attempt.Message);
        }

        [Test]
        public void ARejectionReasonIsShownWhenTheServerGivesOne()
        {
            _attempt.OnDisconnected("Server is full.");
            Assert.AreEqual("Server is full.", _attempt.Message);
        }

        [Test]
        public void AFullMatchRefusalSendsThePlayerBackToTheLobbyWithAReadableMessage()
        {
            _attempt.OnDisconnected(MatchCapacity.FullReason);
            Assert.AreEqual(ConnectionOutcome.ConnectFailed, _attempt.Outcome);
            Assert.AreEqual(ConnectionAttempt.MatchFullMessage, _attempt.Message);
            Assert.AreEqual("The match is full. Try again later.", _attempt.Message);
            Assert.IsFalse(_attempt.InMatch);
        }

        [Test]
        public void ATransportFailureBeforeApprovalIsAFailedConnection()
        {
            _attempt.OnTransportFailure();
            Assert.AreEqual(ConnectionOutcome.ConnectFailed, _attempt.Outcome);
            Assert.AreEqual(ConnectionAttempt.UnreachableMessage, _attempt.Message);
        }

        [Test]
        public void WaitingPastTheTimeoutFailsTheConnection()
        {
            _attempt.Tick(9.9f);
            Assert.AreEqual(ConnectionOutcome.None, _attempt.Outcome);
            _attempt.Tick(0.2f);
            Assert.AreEqual(ConnectionOutcome.ConnectFailed, _attempt.Outcome);
            Assert.AreEqual(ConnectionAttempt.TimeoutMessage, _attempt.Message);
        }

        [Test]
        public void ApprovalStopsTheTimeout()
        {
            _attempt.OnApproved();
            _attempt.Tick(60f);
            Assert.IsTrue(_attempt.IsApproved);
            Assert.AreEqual(ConnectionOutcome.None, _attempt.Outcome);
        }

        [Test]
        public void ADisconnectWhileWaitingForTheMatchIsAFailureShownInTheLobby()
        {
            _attempt.OnApproved();
            _attempt.OnDisconnected("");
            Assert.AreEqual(ConnectionOutcome.ConnectFailed, _attempt.Outcome);
            Assert.AreEqual(ConnectionAttempt.LostMessage, _attempt.Message);
        }

        [Test]
        public void ATransportFailureWhileWaitingForTheMatchIsAFailureShownInTheLobby()
        {
            _attempt.OnApproved();
            _attempt.OnTransportFailure();
            Assert.AreEqual(ConnectionOutcome.ConnectFailed, _attempt.Outcome);
            Assert.AreEqual(ConnectionAttempt.LostMessage, _attempt.Message);
        }

        [Test]
        public void AKickReasonIsShownWhileWaiting()
        {
            _attempt.OnApproved();
            _attempt.OnDisconnected("You were removed.");
            Assert.AreEqual("You were removed.", _attempt.Message);
        }

        [Test]
        public void CancelWhileWaitingForTheMatchCancels()
        {
            _attempt.OnApproved();
            _attempt.Cancel();
            Assert.AreEqual(ConnectionOutcome.Cancelled, _attempt.Outcome);
        }

        [Test]
        public void CancelBeforeApprovalCancels()
        {
            _attempt.Cancel();
            Assert.AreEqual(ConnectionOutcome.Cancelled, _attempt.Outcome);
        }

        [Test]
        public void TheArenaLoadStartingIsThePointOfNoReturn()
        {
            _attempt.OnApproved();
            _attempt.OnArenaLoading();
            Assert.IsTrue(_attempt.InMatch);
            _attempt.Cancel();
            Assert.AreEqual(ConnectionOutcome.None, _attempt.Outcome, "the menu is leaving");
        }

        [Test]
        public void ADisconnectOnceTheArenaIsLoadingLosesTheMatch()
        {
            _attempt.OnApproved();
            _attempt.OnArenaLoading();
            _attempt.OnDisconnected("");
            Assert.AreEqual(ConnectionOutcome.Lost, _attempt.Outcome);
            Assert.AreEqual(ConnectionAttempt.LostMessage, _attempt.Message);
        }

        [Test]
        public void ATransportFailureOnceTheArenaIsLoadingLosesTheMatch()
        {
            _attempt.OnArenaLoading();
            _attempt.OnTransportFailure();
            Assert.AreEqual(ConnectionOutcome.Lost, _attempt.Outcome);
        }

        [Test]
        public void AKickReasonIsShownWhenTheMatchIsLost()
        {
            _attempt.OnArenaLoading();
            _attempt.OnDisconnected("You were removed.");
            Assert.AreEqual("You were removed.", _attempt.Message);
        }

        [Test]
        public void EnteringTheArenaCountsAsApproval()
        {
            _attempt.OnArenaLoading();
            Assert.IsTrue(_attempt.IsApproved, "a client brought straight into a running match was approved");
            _attempt.Tick(60f);
            Assert.AreEqual(ConnectionOutcome.None, _attempt.Outcome);
        }

        [Test]
        public void TheArenaLoadingAfterAnOutcomeChangesNothing()
        {
            _attempt.Cancel();
            _attempt.OnArenaLoading();
            Assert.IsFalse(_attempt.InMatch);
            Assert.AreEqual(ConnectionOutcome.Cancelled, _attempt.Outcome);
        }

        [Test]
        public void TheFirstOutcomeWins()
        {
            _attempt.Cancel();
            _attempt.OnDisconnected("late");
            _attempt.Tick(60f);
            Assert.AreEqual(ConnectionOutcome.Cancelled, _attempt.Outcome);
            Assert.IsNull(_attempt.Message);
        }
    }
}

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
        public void ADisconnectAfterApprovalLosesTheMatch()
        {
            _attempt.OnApproved();
            _attempt.OnDisconnected("");
            Assert.AreEqual(ConnectionOutcome.Lost, _attempt.Outcome);
            Assert.AreEqual(ConnectionAttempt.LostMessage, _attempt.Message);
        }

        [Test]
        public void ATransportFailureAfterApprovalLosesTheMatch()
        {
            _attempt.OnApproved();
            _attempt.OnTransportFailure();
            Assert.AreEqual(ConnectionOutcome.Lost, _attempt.Outcome);
            Assert.AreEqual(ConnectionAttempt.LostMessage, _attempt.Message);
        }

        [Test]
        public void AKickReasonIsShownWhenTheMatchIsLost()
        {
            _attempt.OnApproved();
            _attempt.OnDisconnected("You were removed.");
            Assert.AreEqual("You were removed.", _attempt.Message);
        }

        [Test]
        public void CancelBeforeApprovalCancels()
        {
            _attempt.Cancel();
            Assert.AreEqual(ConnectionOutcome.Cancelled, _attempt.Outcome);
        }

        [Test]
        public void CancelAfterApprovalIsIgnoredBecauseTheMenuIsLeaving()
        {
            _attempt.OnApproved();
            _attempt.Cancel();
            Assert.AreEqual(ConnectionOutcome.None, _attempt.Outcome);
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

using HexFall.Player.Locomotion;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // Ground snapping: after a grounded tick that left the ground (a descent steeper than the stick speed
    // follows), the body is pulled down onto walkable ground within a short distance.
    public class GroundSnapTests
    {
        private const float Max = 0.45f;
        private const float SlopeLimit = 45f;
        private const float Stick = -2f;

        private static float Decide(
            LocomotionStateId state = LocomotionStateId.Grounded,
            bool wasGrounded = true,
            bool groundedAfterMove = false,
            float verticalVelocity = Stick,
            GroundSnapProbe? probe = null,
            float max = Max)
        {
            return GroundSnap.Distance(state, wasGrounded, groundedAfterMove, verticalVelocity,
                probe ?? new GroundSnapProbe(0.25f, 10f), max, SlopeLimit);
        }

        [Test]
        public void ADropWithinTheDistanceOntoWalkableGroundSnapsByThatDrop()
        {
            Assert.AreEqual(0.25f, Decide(), 0.0001f);
        }

        [TestCase(LocomotionStateId.Grounded)]
        [TestCase(LocomotionStateId.Crouch)]
        [TestCase(LocomotionStateId.Slide)]
        public void TheGroundedStatesSnap(LocomotionStateId state)
        {
            Assert.AreEqual(0.25f, Decide(state: state), 0.0001f);
        }

        [TestCase(LocomotionStateId.Jump)]
        [TestCase(LocomotionStateId.Fall)]
        [TestCase(LocomotionStateId.Climb)]
        public void TheAirborneAndClimbStatesNeverSnap(LocomotionStateId state)
        {
            Assert.AreEqual(0f, Decide(state: state));
        }

        [Test]
        public void ABodyThatWasNotOnTheGroundAtTheStartOfTheTickDoesNotSnap()
        {
            Assert.AreEqual(0f, Decide(wasGrounded: false));
        }

        [Test]
        public void ABodyStillOnTheGroundAfterTheMoveDoesNotSnap()
        {
            Assert.AreEqual(0f, Decide(groundedAfterMove: true));
        }

        [Test]
        public void ARisingBodyDoesNotSnap()
        {
            Assert.AreEqual(0f, Decide(verticalVelocity: 0.1f));
        }

        [Test]
        public void ARestingVerticalSpeedStillSnaps()
        {
            Assert.AreEqual(0.25f, Decide(verticalVelocity: 0f), 0.0001f);
        }

        [Test]
        public void ALedgeDeeperThanTheDistanceDoesNotSnap()
        {
            Assert.AreEqual(0f, Decide(probe: new GroundSnapProbe(Max + 0.01f, 0f)));
        }

        [Test]
        public void ADropExactlyTheDistanceSnaps()
        {
            Assert.AreEqual(Max, Decide(probe: new GroundSnapProbe(Max, 0f)), 0.0001f);
        }

        [Test]
        public void NoGroundBelowDoesNotSnap()
        {
            Assert.AreEqual(0f, Decide(probe: GroundSnapProbe.None));
        }

        [Test]
        public void GroundSteeperThanTheSlopeLimitDoesNotSnap()
        {
            Assert.AreEqual(0f, Decide(probe: new GroundSnapProbe(0.2f, SlopeLimit + 1f)));
        }

        [Test]
        public void GroundAtTheSlopeLimitSnaps()
        {
            Assert.AreEqual(0.2f, Decide(probe: new GroundSnapProbe(0.2f, SlopeLimit)), 0.0001f);
        }

        [Test]
        public void ContactDistanceIsNotASnap()
        {
            Assert.AreEqual(0f, Decide(probe: new GroundSnapProbe(0f, 0f)));
        }

        [Test]
        public void ADisabledDistanceNeverSnaps()
        {
            Assert.AreEqual(0f, Decide(max: 0f));
        }

        [Test]
        public void TheDefaultDistanceClearsTheStairRiseWithAMargin()
        {
            Assert.AreEqual(0.45f, new LocomotionSettings().groundSnapDistance, 0.0001f);
        }

        // The machine side: a snapped tick counts as grounded, so a long descent never turns into a Fall.

        [Test]
        public void MarkingTheBodyGroundedResetsTheTimeSinceGrounded()
        {
            var machine = new LocomotionMachine(new LocomotionSettings(), LocomotionStateId.Grounded);
            machine.Tick(new PlayerIntent(Vector2.up, false, false, 0f), new GroundSense(false), 0.05f);
            Assert.Greater(machine.Context.TimeSinceGrounded, 0f);

            machine.MarkGrounded();

            Assert.AreEqual(0f, machine.Context.TimeSinceGrounded);
        }

        [Test]
        public void ADescentThatSnapsEveryTickNeverLeavesGrounded()
        {
            var machine = new LocomotionMachine(new LocomotionSettings(), LocomotionStateId.Grounded);
            var intent = new PlayerIntent(Vector2.up, true, false, 0f);

            // The ground sensor reads "in the air" on every other tick (the body hangs over the next step
            // until the snap), for far longer than the coyote window in total.
            for (var i = 0; i < 200; i++)
            {
                machine.Tick(intent, new GroundSense(i % 2 == 0), 0.02f);
                machine.MarkGrounded();
                Assert.AreEqual(LocomotionStateId.Grounded, machine.Current, "tick " + i);
            }
        }

        [Test]
        public void ALedgeWithNoSnapStillFallsAfterTheCoyoteWindow()
        {
            var settings = new LocomotionSettings();
            var machine = new LocomotionMachine(settings, LocomotionStateId.Grounded);
            var intent = new PlayerIntent(Vector2.up, false, false, 0f);

            for (var i = 0; i < 20; i++) machine.Tick(intent, new GroundSense(false), 0.02f);

            Assert.AreEqual(LocomotionStateId.Fall, machine.Current);
        }
    }
}

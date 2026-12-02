using HexFall.Net;
using HexFall.Player.Locomotion;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // The compact wire form of a locomotion snapshot: small steps survive, jitter below a step does not
    // dirty the network variable, and out-of-range values clamp instead of wrapping.
    public class NetLocomotionTests
    {
        private static LocomotionSnapshot Snapshot(LocomotionStateId state = LocomotionStateId.Grounded, float speed = 0f,
            bool grounded = true, float landing = 0f, float height = 1.8f, bool overPhase = false, bool overDrop = false,
            bool landedOver = false) =>
            new LocomotionSnapshot(state, speed, grounded, landing, height, overPhase, overDrop, landedOver);

        [Test]
        public void Every_state_and_flag_round_trips()
        {
            foreach (LocomotionStateId state in System.Enum.GetValues(typeof(LocomotionStateId)))
            {
                var back = NetLocomotion.From(Snapshot(state, grounded: false, overPhase: true, overDrop: true, landedOver: true)).ToSnapshot();

                Assert.AreEqual(state, back.State);
                Assert.IsFalse(back.Grounded);
                Assert.IsTrue(back.ClimbOverPhase);
                Assert.IsTrue(back.ClimbOverDrop);
                Assert.IsTrue(back.LandedFromClimbOver);
            }
        }

        [Test]
        public void Flags_do_not_bleed_into_each_other()
        {
            var back = NetLocomotion.From(Snapshot(grounded: true, overPhase: false, overDrop: true, landedOver: false)).ToSnapshot();

            Assert.IsTrue(back.Grounded);
            Assert.IsFalse(back.ClimbOverPhase);
            Assert.IsTrue(back.ClimbOverDrop);
            Assert.IsFalse(back.LandedFromClimbOver);
        }

        [Test]
        public void Values_round_trip_within_one_step()
        {
            var back = NetLocomotion.From(Snapshot(speed: 5.93f, landing: 12.34f, height: 1.1f)).ToSnapshot();

            Assert.AreEqual(5.93f, back.PlanarSpeed, NetLocomotion.SpeedStep);
            Assert.AreEqual(12.34f, back.LastLandingSpeed, NetLocomotion.LandingStep);
            Assert.AreEqual(1.1f, back.BodyHeight, NetLocomotion.HeightStep);
        }

        [Test]
        public void Jitter_below_a_step_produces_an_equal_value()
        {
            var a = NetLocomotion.From(Snapshot(speed: 3.500f));
            var b = NetLocomotion.From(Snapshot(speed: 3.501f));

            Assert.AreEqual(a, b);
            Assert.AreNotEqual(a, NetLocomotion.From(Snapshot(speed: 3.6f)));
        }

        [Test]
        public void Out_of_range_values_clamp_instead_of_wrapping()
        {
            var back = NetLocomotion.From(Snapshot(speed: 1e9f, landing: -5f, height: -1f)).ToSnapshot();

            Assert.Greater(back.PlanarSpeed, 100f);
            Assert.AreEqual(0f, back.LastLandingSpeed);
            Assert.AreEqual(0f, back.BodyHeight);
        }

        [Test]
        public void A_default_value_is_unpublished_and_a_converted_snapshot_is_published()
        {
            Assert.IsFalse(default(NetLocomotion).IsPublished);
            Assert.IsTrue(NetLocomotion.From(Snapshot()).IsPublished);
            Assert.IsFalse(NetLocomotion.From(Snapshot()).Equals(default(NetLocomotion)));
        }

        [Test]
        public void The_published_marker_does_not_disturb_the_other_flags()
        {
            var back = NetLocomotion.From(Snapshot(grounded: false, overPhase: true)).ToSnapshot();

            Assert.IsFalse(back.Grounded);
            Assert.IsTrue(back.ClimbOverPhase);
            Assert.IsFalse(back.ClimbOverDrop);
        }

        [Test]
        public void Only_registered_states_are_known()
        {
            foreach (LocomotionStateId state in System.Enum.GetValues(typeof(LocomotionStateId)))
                Assert.IsTrue(NetLocomotion.From(Snapshot(state)).HasKnownState, state.ToString());

            var wild = NetLocomotion.From(Snapshot());
            wild.State = 200;
            Assert.IsFalse(wild.HasKnownState);
            wild.State = (byte)(System.Enum.GetValues(typeof(LocomotionStateId)).Length);
            Assert.IsFalse(wild.HasKnownState, "the first value past the last state is unknown");
        }
    }
}

using System.Collections.Generic;
using HexFall.Player.Locomotion;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // A remote copy shows the owner's locomotion without simulating it: the machine adopts a snapshot the
    // owner published, and the animator bridge reacts to the same StateChanged event it uses offline.
    public class LocomotionMirrorTests
    {
        private static LocomotionMachine NewMachine() => new LocomotionMachine(new LocomotionSettings(), LocomotionStateId.Grounded);

        private static LocomotionSnapshot Snapshot(LocomotionStateId state, float planarSpeed = 0f, bool grounded = true,
            float landingSpeed = 0f, float bodyHeight = 1.8f, bool overPhase = false, bool overDrop = false, bool landedOver = false) =>
            new LocomotionSnapshot(state, planarSpeed, grounded, landingSpeed, bodyHeight, overPhase, overDrop, landedOver);

        [Test]
        public void Mirroring_a_new_state_switches_to_it_and_raises_StateChanged_once()
        {
            var machine = NewMachine();
            var changes = new List<(LocomotionStateId from, LocomotionStateId to)>();
            machine.StateChanged += (from, to) => changes.Add((from, to));

            machine.Mirror(Snapshot(LocomotionStateId.Crouch, bodyHeight: 1.1f));

            Assert.AreEqual(LocomotionStateId.Crouch, machine.Current);
            Assert.AreEqual(1, changes.Count);
            Assert.AreEqual((LocomotionStateId.Grounded, LocomotionStateId.Crouch), changes[0]);
        }

        [Test]
        public void Mirroring_the_same_state_raises_nothing_but_still_updates_the_context()
        {
            var machine = NewMachine();
            var raised = 0;
            machine.StateChanged += (_, __) => raised++;

            machine.Mirror(Snapshot(LocomotionStateId.Grounded, planarSpeed: 3.5f, bodyHeight: 1.8f));

            Assert.AreEqual(0, raised);
            Assert.AreEqual(3.5f, machine.Context.PlanarSpeed, 1e-4f);
        }

        [Test]
        public void The_context_is_updated_before_the_state_change_is_raised()
        {
            var machine = NewMachine();
            float seenSpeed = -1f, seenLanding = -1f;
            var seenLandedOver = false;
            machine.StateChanged += (_, __) =>
            {
                seenSpeed = machine.Context.PlanarSpeed;
                seenLanding = machine.Context.LastLandingSpeed;
                seenLandedOver = machine.Context.LandedFromClimbOver;
            };

            machine.Mirror(Snapshot(LocomotionStateId.Fall, 2f));
            machine.Mirror(Snapshot(LocomotionStateId.Grounded, 0.2f, landingSpeed: 11f, landedOver: true));

            Assert.AreEqual(0.2f, seenSpeed, 1e-4f);
            Assert.AreEqual(11f, seenLanding, 1e-4f);
            Assert.IsTrue(seenLandedOver);
        }

        [Test]
        public void Mirroring_copies_the_climb_and_capsule_values_the_animator_and_hurtbox_read()
        {
            var machine = NewMachine();

            machine.Mirror(Snapshot(LocomotionStateId.Climb, bodyHeight: 1.1f, overPhase: true, overDrop: true));

            Assert.AreEqual(1.1f, machine.Context.BodyHeight, 1e-4f);
            Assert.IsTrue(machine.Context.ClimbOverPhase);
            Assert.IsTrue(machine.Context.ClimbOverDrop);
        }

        [Test]
        public void A_snapshot_of_a_machine_reads_back_what_it_holds()
        {
            var machine = NewMachine();
            machine.Context.PlanarSpeed = 4.25f;
            machine.Context.BodyHeight = 1.1f;
            machine.Context.LastLandingSpeed = 7f;
            machine.Context.ClimbOverPhase = true;

            var snapshot = LocomotionSnapshot.From(machine, grounded: false);

            Assert.AreEqual(LocomotionStateId.Grounded, snapshot.State);
            Assert.AreEqual(4.25f, snapshot.PlanarSpeed, 1e-4f);
            Assert.IsFalse(snapshot.Grounded);
            Assert.AreEqual(7f, snapshot.LastLandingSpeed, 1e-4f);
            Assert.AreEqual(1.1f, snapshot.BodyHeight, 1e-4f);
            Assert.IsTrue(snapshot.ClimbOverPhase);
        }

        [Test]
        public void A_snapshot_with_an_unknown_state_is_ignored_whole_without_throwing()
        {
            var machine = NewMachine();
            machine.Mirror(Snapshot(LocomotionStateId.Slide, planarSpeed: 6f, bodyHeight: 1.1f));
            var raised = 0;
            machine.StateChanged += (_, __) => raised++;

            var accepted = true;
            Assert.DoesNotThrow(() => accepted = machine.Mirror(Snapshot((LocomotionStateId)99, planarSpeed: 1f, bodyHeight: 9f)));

            Assert.IsFalse(accepted);
            Assert.AreEqual(LocomotionStateId.Slide, machine.Current);
            Assert.AreEqual(6f, machine.Context.PlanarSpeed, 1e-4f, "context untouched too");
            Assert.AreEqual(1.1f, machine.Context.BodyHeight, 1e-4f);
            Assert.AreEqual(0, raised);
        }

        [Test]
        public void A_valid_snapshot_reports_that_it_was_adopted()
        {
            Assert.IsTrue(NewMachine().Mirror(Snapshot(LocomotionStateId.Fall)));
        }

        [Test]
        public void A_forced_teleport_leaves_a_climb_that_a_plain_teleport_cannot()
        {
            var machine = NewMachine();
            machine.Mirror(Snapshot(LocomotionStateId.Climb, bodyHeight: 1.1f));

            Assert.IsFalse(machine.Teleport(UnityEngine.Vector3.one, 0f, true), "a plain teleport is ignored while climbing");
            Assert.AreEqual(LocomotionStateId.Climb, machine.Current);

            Assert.IsTrue(machine.ForceTeleport(UnityEngine.Vector3.one, 0f, true));
            Assert.AreEqual(LocomotionStateId.Grounded, machine.Current);
            Assert.AreEqual(UnityEngine.Vector3.one, machine.Context.Position);
        }
    }
}

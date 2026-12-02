using HexFall.Net;
using HexFall.Player.Locomotion;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The server-side check of owner-authoritative movement (DD-024): speed per state, vertical speed,
    // declared teleports with range and cooldown, and how gaps in the samples are treated.
    public class MovementValidatorTests
    {
        private const LocomotionStateId Walk = LocomotionStateId.Grounded;

        private static MovementLimits DefaultLimits() => MovementLimits.From(new LocomotionSettings(), new MovementTuning());

        private static MovementValidator Validator() => new MovementValidator(DefaultLimits());

        private static MovementValidator Started(Vector3 at, double time = 0d, LocomotionStateId state = Walk)
        {
            var validator = Validator();
            validator.Validate(at, time, state);
            return validator;
        }

        [Test]
        public void The_limits_come_from_the_motor_tuning()
        {
            var settings = new LocomotionSettings();
            var limits = DefaultLimits();

            Assert.AreEqual(settings.sprintSpeed, limits.HorizontalSpeed(LocomotionStateId.Grounded), 1e-4f);
            Assert.AreEqual(settings.crouchSpeed, limits.HorizontalSpeed(LocomotionStateId.Crouch), 1e-4f);
            Assert.AreEqual(settings.sprintSpeed + settings.slideBoostCapMargin, limits.HorizontalSpeed(LocomotionStateId.Slide), 1e-4f);
            Assert.AreEqual(limits.HorizontalSpeed(LocomotionStateId.Slide), limits.HorizontalSpeed(LocomotionStateId.Jump), 1e-4f);
            Assert.AreEqual(limits.HorizontalSpeed(LocomotionStateId.Slide), limits.HorizontalSpeed(LocomotionStateId.Fall), 1e-4f);
            Assert.AreEqual(limits.HorizontalSpeed(LocomotionStateId.Grounded), limits.HorizontalSpeed(LocomotionStateId.Climb), 1e-4f);
            Assert.AreEqual(-settings.terminalVelocity, limits.MaxDescentSpeed, 1e-4f);
            Assert.GreaterOrEqual(limits.MaxAscentSpeed, Mathf.Sqrt(2f * -settings.gravity * settings.jumpHeight));
        }

        [Test]
        public void The_first_sample_is_accepted_wherever_it_is()
        {
            var verdict = Validator().Validate(new Vector3(500f, 20f, -300f), 12d, Walk);

            Assert.IsTrue(verdict.Accepted);
            Assert.AreEqual(MovementViolation.None, verdict.Violation);
            Assert.AreEqual(new Vector3(500f, 20f, -300f), verdict.Position);
        }

        [Test]
        public void Moving_at_sprint_speed_is_accepted()
        {
            var validator = Started(Vector3.zero);

            for (var i = 1; i <= 30; i++)
            {
                var verdict = validator.Validate(new Vector3(0f, 0f, 6f * 0.1f * i), 0.1d * i, Walk);
                Assert.IsTrue(verdict.Accepted, "sample " + i);
            }
        }

        [Test]
        public void Jitter_above_the_speed_limit_inside_the_tolerance_is_accepted()
        {
            var validator = Started(Vector3.zero);

            // Sprint is 6 m/s; the tolerance allows 25% more plus a position slack.
            var verdict = validator.Validate(new Vector3(0f, 0f, 7f * 0.5f), 0.5d, Walk);

            Assert.IsTrue(verdict.Accepted);
        }

        [Test]
        public void Moving_faster_than_any_state_allows_is_rejected_and_corrected_to_the_last_accepted_position()
        {
            var validator = Started(new Vector3(1f, 0f, 2f));

            var verdict = validator.Validate(new Vector3(1f, 0f, 12f), 0.5d, Walk);

            Assert.IsFalse(verdict.Accepted);
            Assert.AreEqual(MovementViolation.HorizontalSpeed, verdict.Violation);
            Assert.AreEqual(new Vector3(1f, 0f, 2f), verdict.Position);
        }

        [Test]
        public void A_rejected_sample_does_not_move_the_baseline()
        {
            var validator = Started(Vector3.zero);
            validator.Validate(new Vector3(0f, 0f, 50f), 0.5d, Walk);

            var verdict = validator.Validate(new Vector3(0f, 0f, 1f), 1d, Walk);

            Assert.IsTrue(verdict.Accepted);
            Assert.AreEqual(new Vector3(0f, 0f, 1f), verdict.Position);
        }

        [Test]
        public void The_speed_limit_follows_the_claimed_state()
        {
            // 5 m/s over one second: fine on foot, impossible while crouched.
            var crouched = Started(Vector3.zero, 0d, LocomotionStateId.Crouch);
            var crouchVerdict = crouched.Validate(new Vector3(0f, 0f, 5f), 1d, LocomotionStateId.Crouch);
            var standing = Started(Vector3.zero);
            var standingVerdict = standing.Validate(new Vector3(0f, 0f, 5f), 1d, Walk);

            Assert.IsFalse(crouchVerdict.Accepted);
            Assert.IsTrue(standingVerdict.Accepted);
        }

        [Test]
        public void A_slide_may_exceed_sprint_speed_up_to_the_boost_cap()
        {
            var validator = Started(Vector3.zero, 0d, LocomotionStateId.Slide);

            var verdict = validator.Validate(new Vector3(0f, 0f, 8f), 1d, LocomotionStateId.Slide);

            Assert.IsTrue(verdict.Accepted);
        }

        [Test]
        public void A_faster_state_keeps_its_limit_briefly_after_it_ends()
        {
            // A slide that ends in a crouch is still decelerating from slide speed.
            var validator = Started(Vector3.zero, 0d, LocomotionStateId.Slide);

            var verdict = validator.Validate(new Vector3(0f, 0f, 2f), 0.3d, LocomotionStateId.Crouch);

            Assert.IsTrue(verdict.Accepted);
        }

        [Test]
        public void The_faster_limit_is_gone_once_the_grace_has_passed()
        {
            var validator = Started(Vector3.zero, 0d, LocomotionStateId.Slide);
            validator.Validate(new Vector3(0f, 0f, 0.1f), 0.1d, LocomotionStateId.Crouch);

            // 3 m in 0.6 s is 5 m/s, far over the crouch limit, and the slide was 0.7 s ago.
            var verdict = validator.Validate(new Vector3(0f, 0f, 3f), 0.8d, LocomotionStateId.Crouch);

            Assert.IsFalse(verdict.Accepted);
        }

        [Test]
        public void An_unknown_state_is_judged_by_the_most_permissive_limit()
        {
            var validator = Started(Vector3.zero);

            var accepted = validator.Validate(new Vector3(0f, 0f, 8f), 1d, null);
            var rejected = Started(Vector3.zero).Validate(new Vector3(0f, 0f, 30f), 1d, null);

            Assert.IsTrue(accepted.Accepted);
            Assert.IsFalse(rejected.Accepted);
        }

        [Test]
        public void Rising_faster_than_a_launch_is_rejected_and_a_jump_is_accepted()
        {
            var jump = Started(Vector3.zero).Validate(new Vector3(0f, 1.5f, 0f), 0.3d, LocomotionStateId.Jump);
            var hack = Started(Vector3.zero).Validate(new Vector3(0f, 15f, 0f), 0.3d, LocomotionStateId.Jump);

            Assert.IsTrue(jump.Accepted);
            Assert.IsFalse(hack.Accepted);
            Assert.AreEqual(MovementViolation.VerticalSpeed, hack.Violation);
            Assert.AreEqual(Vector3.zero, hack.Position);
        }

        [Test]
        public void Falling_at_terminal_velocity_is_accepted_and_faster_is_rejected()
        {
            var fall = Started(new Vector3(0f, 100f, 0f)).Validate(new Vector3(0f, 100f - 50f * 0.5f, 0f), 0.5d, LocomotionStateId.Fall);
            var hack = Started(new Vector3(0f, 100f, 0f)).Validate(new Vector3(0f, 100f - 200f * 0.5f, 0f), 0.5d, LocomotionStateId.Fall);

            Assert.IsTrue(fall.Accepted);
            Assert.IsFalse(hack.Accepted);
            Assert.AreEqual(MovementViolation.VerticalSpeed, hack.Violation);
        }

        [Test]
        public void A_sample_at_the_same_time_is_judged_as_one_minimum_interval()
        {
            // Duplicate or reordered timestamps (dt <= 0) never divide by zero and never buy a free jump.
            var validator = Started(Vector3.zero, 5d);

            var same = validator.Validate(new Vector3(0f, 0f, 0.1f), 5d, Walk);
            var backwards = validator.Validate(new Vector3(0f, 0f, 0.2f), 4d, Walk);
            var jump = validator.Validate(new Vector3(0f, 0f, 20f), 5d, Walk);

            Assert.IsTrue(same.Accepted);
            Assert.IsTrue(backwards.Accepted);
            Assert.IsFalse(jump.Accepted);
        }

        [Test]
        public void A_long_gap_earns_only_a_bounded_allowance()
        {
            // Standing still for ten seconds must not bank ten seconds of sprinting.
            var near = Started(Vector3.zero).Validate(new Vector3(0f, 0f, 5f), 10d, Walk);
            var far = Started(Vector3.zero).Validate(new Vector3(0f, 0f, 40f), 10d, Walk);

            Assert.IsTrue(near.Accepted, "a short move after a long gap is a lag burst");
            Assert.IsFalse(far.Accepted, "a long move after a long gap is not");
        }

        [Test]
        public void A_jump_without_a_declared_teleport_is_rejected()
        {
            var verdict = Started(Vector3.zero).Validate(new Vector3(0f, 0f, 30f), 0.1d, Walk);

            Assert.IsFalse(verdict.Accepted);
            Assert.AreEqual(MovementViolation.HorizontalSpeed, verdict.Violation);
        }

        [Test]
        public void A_declared_teleport_in_range_is_accepted_and_moves_the_baseline()
        {
            var validator = Started(Vector3.zero);
            validator.DeclareTeleport(new Vector3(30f, 0f, 0f), 0.1d);

            var teleport = validator.Validate(new Vector3(30f, 0f, 0f), 0.15d, Walk);
            var next = validator.Validate(new Vector3(30f, 0f, 0.6f), 0.25d, Walk);

            Assert.IsTrue(teleport.Accepted);
            Assert.AreEqual(new Vector3(30f, 0f, 0f), teleport.Position);
            Assert.IsTrue(next.Accepted, "normal movement continues from the arrival");
        }

        [Test]
        public void A_declared_teleport_beyond_the_range_is_rejected()
        {
            var limits = DefaultLimits();
            var validator = new MovementValidator(limits);
            validator.Validate(Vector3.zero, 0d, Walk);
            var destination = new Vector3(limits.TeleportMaxRange + 5f, 0f, 0f);
            validator.DeclareTeleport(destination, 0.1d);

            var verdict = validator.Validate(destination, 0.15d, Walk);

            Assert.IsFalse(verdict.Accepted);
            Assert.AreEqual(MovementViolation.TeleportRange, verdict.Violation);
            Assert.AreEqual(Vector3.zero, verdict.Position);
        }

        [Test]
        public void A_second_teleport_inside_the_cooldown_is_rejected_and_one_after_it_is_accepted()
        {
            var limits = DefaultLimits();
            var validator = new MovementValidator(limits);
            validator.Validate(Vector3.zero, 0d, Walk);
            validator.DeclareTeleport(new Vector3(20f, 0f, 0f), 0.1d);
            Assert.IsTrue(validator.Validate(new Vector3(20f, 0f, 0f), 0.15d, Walk).Accepted);

            validator.DeclareTeleport(new Vector3(40f, 0f, 0f), 0.2d);
            var tooSoon = validator.Validate(new Vector3(40f, 0f, 0f), 0.25d, Walk);
            var laterTime = 0.15d + limits.TeleportMinCooldown + 0.05d;
            validator.DeclareTeleport(new Vector3(40f, 0f, 0f), laterTime);
            var later = validator.Validate(new Vector3(40f, 0f, 0f), laterTime + 0.02d, Walk);

            Assert.IsFalse(tooSoon.Accepted);
            Assert.AreEqual(MovementViolation.TeleportCooldown, tooSoon.Violation);
            Assert.AreEqual(new Vector3(20f, 0f, 0f), tooSoon.Position);
            Assert.IsTrue(later.Accepted);
        }

        [Test]
        public void A_declaration_covers_one_teleport_only()
        {
            var validator = Started(Vector3.zero);
            validator.DeclareTeleport(new Vector3(20f, 0f, 0f), 0.1d);
            validator.Validate(new Vector3(20f, 0f, 0f), 0.15d, Walk);

            var second = validator.Validate(new Vector3(40f, 0f, 0f), 5d, Walk);

            Assert.IsFalse(second.Accepted);
        }

        [Test]
        public void A_declaration_does_not_cover_a_different_destination()
        {
            var validator = Started(Vector3.zero);
            validator.DeclareTeleport(new Vector3(20f, 0f, 0f), 0.1d);

            var verdict = validator.Validate(new Vector3(-20f, 0f, 0f), 0.15d, Walk);

            Assert.IsFalse(verdict.Accepted);
        }

        [Test]
        public void An_old_declaration_expires()
        {
            var limits = DefaultLimits();
            var validator = new MovementValidator(limits);
            validator.Validate(Vector3.zero, 0d, Walk);
            validator.DeclareTeleport(new Vector3(20f, 0f, 0f), 0.1d);

            var verdict = validator.Validate(new Vector3(20f, 0f, 0f), 0.1d + limits.TeleportIntentLifetime + 0.5d, Walk);

            Assert.IsFalse(verdict.Accepted);
        }

        [Test]
        public void A_samples_before_the_arrival_are_judged_normally_while_a_declaration_waits()
        {
            var validator = Started(Vector3.zero);
            validator.DeclareTeleport(new Vector3(20f, 0f, 0f), 0.1d);

            var stale = validator.Validate(new Vector3(0f, 0f, 0.3f), 0.15d, Walk);
            var arrival = validator.Validate(new Vector3(20f, 0f, 0f), 0.2d, Walk);

            Assert.IsTrue(stale.Accepted);
            Assert.IsTrue(arrival.Accepted);
        }

        [Test]
        public void Resetting_places_the_baseline_without_a_violation_and_without_using_the_cooldown()
        {
            var validator = Started(Vector3.zero);
            validator.Reset(new Vector3(100f, 0f, 100f), 1d);
            var next = validator.Validate(new Vector3(100f, 0f, 100.3f), 1.1d, Walk);
            validator.DeclareTeleport(new Vector3(120f, 0f, 100f), 1.15d);
            var teleport = validator.Validate(new Vector3(120f, 0f, 100f), 1.2d, Walk);

            Assert.IsTrue(next.Accepted);
            Assert.IsTrue(teleport.Accepted);
        }

        [Test]
        public void A_validator_without_a_baseline_accepts_and_a_reset_gives_it_one()
        {
            var validator = Validator();

            Assert.IsFalse(validator.HasBaseline);
            validator.Reset(new Vector3(3f, 0f, 3f), 0d);
            Assert.IsTrue(validator.HasBaseline);
            Assert.AreEqual(new Vector3(3f, 0f, 3f), validator.LastAccepted);
        }
    }

    public class MovementValidationRulesTests
    {
        [Test]
        public void A_dedicated_server_validates_every_player()
        {
            Assert.IsTrue(MovementValidationRules.Validates(isServer: true, isOwner: false, validateHost: false));
        }

        [Test]
        public void The_host_does_not_validate_its_own_player_by_default()
        {
            Assert.IsFalse(MovementValidationRules.Validates(isServer: true, isOwner: true, validateHost: false));
        }

        [Test]
        public void The_host_can_be_asked_to_validate_its_own_player()
        {
            Assert.IsTrue(MovementValidationRules.Validates(isServer: true, isOwner: true, validateHost: true));
        }

        [Test]
        public void A_client_never_validates()
        {
            Assert.IsFalse(MovementValidationRules.Validates(isServer: false, isOwner: true, validateHost: true));
            Assert.IsFalse(MovementValidationRules.Validates(isServer: false, isOwner: false, validateHost: false));
        }
    }
}

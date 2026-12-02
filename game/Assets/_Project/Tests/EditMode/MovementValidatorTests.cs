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

            // The owner is being sent back to the baseline: a sample that lands there is accepted from it.
            var verdict = validator.Validate(new Vector3(0f, 0f, 0.2f), 1d, Walk);

            Assert.IsTrue(verdict.Accepted);
            Assert.AreEqual(new Vector3(0f, 0f, 0.2f), verdict.Position);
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
            // The owner is sent back to its last accepted position before it may teleport again.
            Assert.IsTrue(validator.Validate(new Vector3(20f, 0f, 0f), 0.3d, Walk).Accepted);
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

            // 80 m is beyond what even the longest credited silence allows on foot.
            var second = validator.Validate(new Vector3(100f, 0f, 0f), 5d, Walk);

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

        // ---- error budget (leaky bucket) ----

        private static Vector3 Z(float z, float y = 0f) => new Vector3(0f, y, z);

        [Test]
        public void Taking_the_slack_on_every_sample_is_rejected_within_a_few_samples()
        {
            // The old check re-granted the 0.5 m slack on every sample: 6 * 1.25 * dt + 0.5 per tick at 30 Hz
            // is ~22.5 m/s with no violation. The budget is spent, not re-granted.
            var validator = Started(Vector3.zero);
            const double dt = 1d / 30d;
            var perTick = 6f * 1.25f * (float)dt + 0.5f;

            var rejectedAt = -1;
            for (var i = 1; i <= 30 && rejectedAt < 0; i++)
                if (!validator.Validate(Z(perTick * i), dt * i, Walk).Accepted) rejectedAt = i;

            Assert.Greater(rejectedAt, 0, "sustained over-speed was never rejected");
            Assert.LessOrEqual(rejectedAt, 3);
        }

        [Test]
        public void Sprinting_at_the_limit_for_a_long_time_is_accepted_with_jittery_intervals()
        {
            var validator = Started(Vector3.zero);
            var time = 0d;
            for (var i = 1; i <= 900; i++)
            {
                time += i % 2 == 0 ? 1d / 60d : 1d / 20d; // alternating short and long server intervals
                var verdict = validator.Validate(Z(6f * (float)time), time, Walk);
                Assert.IsTrue(verdict.Accepted, "sample " + i);
            }
        }

        [Test]
        public void A_burst_inside_the_budget_is_accepted_and_the_budget_refills_with_time()
        {
            var validator = Started(Vector3.zero);
            const double dt = 1d / 30d;
            var z = 0f;
            var time = 0d;

            // One 0.4 m excess is inside the 0.5 m budget.
            time += dt; z += 6f * 1.25f * (float)dt + 0.4f;
            Assert.IsTrue(validator.Validate(Z(z), time, Walk).Accepted);

            // Two seconds of honest walking pays the debt back.
            for (var i = 0; i < 60; i++)
            {
                time += dt; z += 3f * (float)dt;
                Assert.IsTrue(validator.Validate(Z(z), time, Walk).Accepted);
            }

            time += dt; z += 6f * 1.25f * (float)dt + 0.4f;
            Assert.IsTrue(validator.Validate(Z(z), time, Walk).Accepted, "the budget refilled");
        }

        [Test]
        public void Rising_while_claiming_to_stand_is_rejected()
        {
            var validator = Started(Vector3.zero);
            const double dt = 1d / 30d;

            var rejectedAt = -1;
            for (var i = 1; i <= 30 && rejectedAt < 0; i++)
                if (!validator.Validate(Z(0f, 0.2f * i), dt * i, Walk).Accepted) rejectedAt = i;

            Assert.Greater(rejectedAt, 0);
            Assert.LessOrEqual(rejectedAt, 5);
        }

        // ---- airborne rise budget and hovering ----

        // Feeds a frictionless ballistic arc (sampled at 30 Hz) and returns the first rejection, or null.
        private static MovementVerdict? FlyArc(MovementValidator validator, float apex, ref double time, float groundY, Vector3 at)
        {
            var settings = new LocomotionSettings();
            var gravity = -settings.gravity;
            var v = Mathf.Sqrt(2f * gravity * apex);
            var y = groundY;
            const float dt = 1f / 30f;
            for (var step = 0; step < 600; step++)
            {
                time += dt;
                v -= gravity * dt;
                y += v * dt;
                var landed = v < 0f && y <= groundY;
                if (landed) y = groundY;
                var state = landed ? Walk : v > 0f ? LocomotionStateId.Jump : LocomotionStateId.Fall;
                var verdict = validator.Validate(new Vector3(at.x, y, at.z), time, state);
                if (!verdict.Accepted) return verdict;
                if (landed) return null;
            }
            return null;
        }

        [Test]
        public void A_legitimate_jump_is_accepted_and_so_is_the_next_one()
        {
            var validator = Started(Vector3.zero);
            var time = 0d;
            var settings = new LocomotionSettings();

            Assert.IsNull(FlyArc(validator, settings.jumpHeight, ref time, 0f, Vector3.zero));
            Assert.IsNull(FlyArc(validator, settings.jumpHeight, ref time, 0f, Vector3.zero), "grounded again refills the rise budget");
        }

        [Test]
        public void A_legitimate_launch_to_the_highest_apex_is_accepted()
        {
            var validator = Started(Vector3.zero);
            var time = 0d;

            Assert.IsNull(FlyArc(validator, new MovementTuning().maxLaunchHeight, ref time, 0f, Vector3.zero));
        }

        [Test]
        public void Rising_forever_is_rejected_once_the_rise_budget_is_spent()
        {
            var validator = Started(Vector3.zero);
            const double dt = 1d / 30d;

            MovementVerdict? first = null;
            for (var i = 1; i <= 300 && first == null; i++)
            {
                // 3 m/s up claiming a jump: slow enough for the speed limit, but not for ever.
                var verdict = validator.Validate(Z(0f, 0.1f * i), dt * i, LocomotionStateId.Jump);
                if (!verdict.Accepted) first = verdict;
            }

            Assert.IsNotNull(first, "flying was never detected");
            Assert.AreEqual(MovementViolation.Flying, first.Value.Violation);
        }

        [Test]
        public void Hovering_in_the_air_is_rejected_after_the_grace()
        {
            var validator = Started(Vector3.zero);
            const double dt = 1d / 30d;
            var limits = DefaultLimits();

            MovementVerdict? first = null;
            double rejectedTime = 0d;
            for (var i = 1; i <= 90 && first == null; i++)
            {
                var verdict = validator.Validate(Z(0f, 1f), dt * i, LocomotionStateId.Fall);
                if (!verdict.Accepted) { first = verdict; rejectedTime = dt * i; }
            }

            Assert.IsNotNull(first, "hovering was never detected");
            Assert.AreEqual(MovementViolation.Hover, first.Value.Violation);
            Assert.GreaterOrEqual(rejectedTime, limits.Tuning.hoverGraceSeconds);
        }

        [Test]
        public void Hovering_just_inside_the_grace_is_accepted()
        {
            var validator = Started(Vector3.zero);
            const double dt = 1d / 30d;
            var seconds = new MovementTuning().hoverGraceSeconds - 0.1f;

            for (var i = 1; dt * i < seconds; i++)
                Assert.IsTrue(validator.Validate(Z(0f, 1f), dt * i, LocomotionStateId.Jump).Accepted, "sample " + i);
        }

        [Test]
        public void Dithering_up_and_down_in_the_air_does_not_escape_the_hover_rule()
        {
            var validator = Started(Vector3.zero);
            const double dt = 1d / 30d;

            var detected = false;
            for (var i = 1; i <= 120 && !detected; i++)
                detected = !validator.Validate(Z(0f, 1f + (i % 2 == 0 ? 0.05f : -0.05f)), dt * i, LocomotionStateId.Fall).Accepted;

            Assert.IsTrue(detected);
        }

        [Test]
        public void Climbing_is_exempt_from_the_rise_and_hover_rules()
        {
            var validator = Started(Vector3.zero);
            const double dt = 1d / 30d;
            var i = 1;

            // The highest ledge (1.2 m) climbed in 0.67 s, then two seconds hanging still (the climb cap, not the
            // hover rule, bounds the rise: see MovementValidatorGroundTests).
            for (; i <= 20; i++)
                Assert.IsTrue(validator.Validate(Z(0f, 1.2f * i / 20f), dt * i, LocomotionStateId.Climb).Accepted, "climb " + i);
            for (; i <= 80; i++)
                Assert.IsTrue(validator.Validate(Z(0f, 1.2f), dt * i, LocomotionStateId.Climb).Accepted, "hang " + i);
        }

        [Test]
        public void An_unpublished_state_cannot_fly_past_the_rise_budget()
        {
            var validator = Started(Vector3.zero);
            const double dt = 1d / 30d;

            var detected = false;
            for (var i = 1; i <= 300 && !detected; i++)
                detected = !validator.Validate(Z(0f, 0.1f * i), dt * i, null).Accepted;

            Assert.IsTrue(detected);
        }

        // ---- teleport cooldown ----

        [Test]
        public void Two_declared_teleports_a_gate_cooldown_apart_in_arrival_time_are_accepted()
        {
            // The rune circle gate cools down per circle for 0.5 s, but arrival times are the server's and
            // jitter, so the server cooldown stays well under it.
            var validator = Started(Vector3.zero);
            validator.DeclareTeleport(new Vector3(20f, 0f, 0f), 0.1d);
            Assert.IsTrue(validator.Validate(new Vector3(20f, 0f, 0f), 0.15d, Walk).Accepted);

            validator.DeclareTeleport(new Vector3(40f, 0f, 0f), 0.4d);
            var second = validator.Validate(new Vector3(40f, 0f, 0f), 0.45d, Walk);

            Assert.IsTrue(second.Accepted);
        }

        // ---- stalls ----

        [Test]
        public void A_stall_of_a_second_and_a_half_at_sprint_speed_is_accepted()
        {
            var verdict = Started(Vector3.zero).Validate(Z(6f * 1.5f), 1.5d, Walk);

            Assert.IsTrue(verdict.Accepted);
        }

        [Test]
        public void A_ten_second_silence_does_not_excuse_a_hundred_metre_jump()
        {
            var verdict = Started(Vector3.zero).Validate(Z(100f), 10d, Walk);

            Assert.IsFalse(verdict.Accepted);
        }

        // ---- correction sequence ----

        private static MovementValidator Rejected(out MovementVerdict first)
        {
            var validator = Started(new Vector3(1f, 0f, 2f));
            first = validator.Validate(new Vector3(1f, 0f, 60f), 0.5d, Walk);
            return validator;
        }

        [Test]
        public void A_rejection_starts_a_correction_and_reports_one_new_incident()
        {
            var validator = Rejected(out var first);

            Assert.IsFalse(first.Accepted);
            Assert.AreEqual(MovementOutcome.Rejected, first.Outcome);
            Assert.AreEqual(new Vector3(1f, 0f, 2f), first.Position);
            Assert.IsTrue(validator.IsCorrecting);
        }

        [Test]
        public void Samples_still_in_flight_during_a_correction_are_ignored_without_new_incidents()
        {
            var validator = Rejected(out _);

            for (var i = 1; i <= 10; i++)
            {
                var verdict = validator.Validate(new Vector3(1f, 0f, 60f + i), 0.5d + 0.05d * i, Walk);
                Assert.IsFalse(verdict.Accepted);
                Assert.AreEqual(MovementOutcome.Ignored, verdict.Outcome, "sample " + i);
            }

            Assert.IsTrue(validator.IsCorrecting);
        }

        [Test]
        public void A_sample_that_lands_on_the_correction_target_ends_the_correction()
        {
            var validator = Rejected(out _);
            validator.Validate(new Vector3(1f, 0f, 60f), 0.55d, Walk);

            var landed = validator.Validate(new Vector3(1f, 0f, 2.1f), 0.6d, Walk);
            var next = validator.Validate(new Vector3(1f, 0f, 2.4f), 0.7d, Walk);

            Assert.IsTrue(landed.Accepted);
            Assert.IsFalse(validator.IsCorrecting);
            Assert.IsTrue(next.Accepted);
        }

        [Test]
        public void A_correction_that_never_lands_is_resent_once_without_a_new_incident()
        {
            var validator = Rejected(out _);
            var timeout = DefaultLimits().Tuning.correctionTimeoutSeconds;

            var late = validator.Validate(new Vector3(1f, 0f, 60f), 0.5d + timeout + 0.05d, Walk);
            var again = validator.Validate(new Vector3(1f, 0f, 60f), 0.5d + timeout + 0.1d, Walk);

            Assert.AreEqual(MovementOutcome.Resend, late.Outcome);
            Assert.AreEqual(new Vector3(1f, 0f, 2f), late.Position);
            Assert.AreEqual(MovementOutcome.Ignored, again.Outcome, "only one resend per timeout");
        }

        [Test]
        public void An_owner_that_ignores_the_resend_too_is_a_new_incident()
        {
            var validator = Rejected(out _);
            var timeout = DefaultLimits().Tuning.correctionTimeoutSeconds;
            var t = 0.5d + timeout + 0.05d;
            validator.Validate(new Vector3(1f, 0f, 60f), t, Walk);

            var second = validator.Validate(new Vector3(1f, 0f, 60f), t + timeout + 0.05d, Walk);

            Assert.AreEqual(MovementOutcome.Rejected, second.Outcome);
        }

        [Test]
        public void A_standing_owner_whose_correction_was_dropped_is_rechecked_and_resent()
        {
            // The same far position sampled again and again (the transform never changed) must still time out.
            var validator = Rejected(out _);

            var resent = false;
            for (var i = 1; i <= 100 && !resent; i++)
                resent = validator.Validate(new Vector3(1f, 0f, 60f), 0.5d + 0.05d * i, Walk).Outcome == MovementOutcome.Resend;

            Assert.IsTrue(resent);
            Assert.IsTrue(validator.IsCorrecting);
        }

        [Test]
        public void A_teleport_declared_during_a_correction_is_not_honoured()
        {
            var validator = Rejected(out _);
            validator.DeclareTeleport(new Vector3(30f, 0f, 2f), 0.52d);

            var verdict = validator.Validate(new Vector3(30f, 0f, 2f), 0.56d, Walk);

            Assert.AreEqual(MovementOutcome.Ignored, verdict.Outcome);
        }

        [Test]
        public void Placing_the_player_ends_a_pending_correction()
        {
            var validator = Rejected(out _);

            validator.Reset(new Vector3(9f, 0f, 9f), 1d);

            Assert.IsFalse(validator.IsCorrecting);
            Assert.IsTrue(validator.Validate(new Vector3(9f, 0f, 9.2f), 1.1d, Walk).Accepted);
        }

        [Test]
        public void A_rejection_does_not_hand_out_a_fresh_rise_budget()
        {
            // Rising past the budget, being corrected back to the high baseline and landing there must not
            // restart the allowance from that height.
            var validator = Started(Vector3.zero);
            const double dt = 1d / 30d;
            var i = 1;
            for (; i <= 300; i++)
                if (!validator.Validate(Z(0f, 0.1f * i), dt * i, LocomotionStateId.Jump).Accepted) break;
            var baseline = validator.LastAccepted;
            validator.Validate(baseline, dt * (i + 1), LocomotionStateId.Jump); // lands on the target

            var again = false;
            for (var k = 1; k <= 60 && !again; k++)
                again = !validator.Validate(baseline + Z(0f, 0.1f * k), dt * (i + 1 + k), LocomotionStateId.Jump).Accepted;

            Assert.IsTrue(again, "the second climb from the corrected height had budget left");
        }

        [Test]
        public void The_correction_rpc_can_only_be_invoked_by_the_server()
        {
            var method = typeof(NetworkMovementValidation).GetMethod("CorrectRpc",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(method);

            var attribute = (Unity.Netcode.RpcAttribute)System.Attribute.GetCustomAttribute(method, typeof(Unity.Netcode.RpcAttribute));

            Assert.IsNotNull(attribute);
            Assert.AreEqual(Unity.Netcode.RpcInvokePermission.Server, attribute.InvokePermission);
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

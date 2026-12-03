using HexFall.Net;
using HexFall.Player.Locomotion;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // T5c: server-owned placement, a server ground check instead of an owner-claimed ground, a climb cap,
    // sampling a body that does not move, and an unknown state counted as airborne.
    public class MovementValidatorGroundTests
    {
        private const LocomotionStateId Walk = LocomotionStateId.Grounded;

        private sealed class FakeProbe : IGroundProbe
        {
            public bool Ground = true;
            // Metres the ground lies below the probed position.
            public float Below = 0f;
            public int Probes;

            public GroundProbeResult Probe(Vector3 position)
            {
                Probes++;
                return Ground ? new GroundProbeResult(true, position.y - Below) : GroundProbeResult.None;
            }
        }

        private static MovementLimits Limits() => MovementLimits.From(new LocomotionSettings(), new MovementTuning());

        private static MovementValidator Started(Vector3 at, IGroundProbe probe, LocomotionStateId state = Walk, double time = 0d)
        {
            var validator = new MovementValidator(Limits(), probe);
            validator.Validate(at, time, state);
            return validator;
        }

        // ---- server placement ----

        [Test]
        public void A_placement_ignores_samples_elsewhere_and_accepts_the_one_that_lands_on_the_slot()
        {
            var validator = new MovementValidator(Limits());
            var slot = new Vector3(4f, 0f, 0f);
            validator.PlaceAt(slot, 0d);

            var elsewhere = validator.Validate(Vector3.zero, 0.1d, Walk);
            Assert.AreEqual(MovementOutcome.Ignored, elsewhere.Outcome);
            Assert.IsTrue(validator.IsCorrecting);

            var landed = validator.Validate(slot + new Vector3(0.1f, 0f, 0f), 0.3d, Walk);
            Assert.IsTrue(landed.Accepted);
            Assert.IsFalse(validator.IsCorrecting);
            Assert.AreEqual(slot + new Vector3(0.1f, 0f, 0f), validator.LastAccepted);
        }

        [Test]
        public void A_placement_is_not_a_strike_and_waits_longer_than_a_correction_before_resending()
        {
            var validator = new MovementValidator(Limits());
            validator.PlaceAt(new Vector3(4f, 0f, 0f), 0d);
            var tuning = new MovementTuning();

            Assert.AreEqual(MovementOutcome.Ignored, validator.Validate(Vector3.zero, tuning.correctionTimeoutSeconds + 0.5d, Walk).Outcome);
            var resend = validator.Validate(Vector3.zero, tuning.placementTimeoutSeconds + 0.1d, Walk);
            Assert.AreEqual(MovementOutcome.Resend, resend.Outcome);
            Assert.AreEqual(new Vector3(4f, 0f, 0f), resend.Position);
        }

        [Test]
        public void A_declared_teleport_is_ignored_while_the_placement_is_pending()
        {
            var validator = new MovementValidator(Limits());
            validator.PlaceAt(new Vector3(4f, 0f, 0f), 0d);
            validator.DeclareTeleport(new Vector3(30f, 0f, 0f), 0.1d);

            var verdict = validator.Validate(new Vector3(30f, 0f, 0f), 0.2d, Walk);

            Assert.AreEqual(MovementOutcome.Ignored, verdict.Outcome);
        }

        [Test]
        public void A_placement_does_not_spend_the_teleport_cooldown()
        {
            var validator = new MovementValidator(Limits());
            validator.PlaceAt(new Vector3(4f, 0f, 0f), 0d);
            validator.Validate(new Vector3(4f, 0f, 0f), 0.1d, Walk);

            validator.DeclareTeleport(new Vector3(20f, 0f, 4f), 0.12d);
            Assert.IsTrue(validator.Validate(new Vector3(20f, 0f, 4f), 0.15d, Walk).Accepted);
        }

        // ---- ground check ----

        [Test]
        public void Without_ground_under_the_body_a_grounded_claim_cannot_climb_forever()
        {
            var validator = Started(Vector3.zero, new FakeProbe { Ground = false });

            var rejected = false;
            for (var i = 1; i <= 40 && !rejected; i++)
            {
                // 6 m/s up a 45 degree slope: allowed by the slope rule while the claim is trusted.
                var verdict = validator.Validate(new Vector3(0f, 0.6f * i, 0.6f * i), 0.1d * i, Walk);
                rejected = !verdict.Accepted;
                if (rejected) Assert.AreEqual(MovementViolation.Flying, verdict.Violation);
            }
            Assert.IsTrue(rejected, "an unsupported grounded claim climbed 24 m");
        }

        [Test]
        public void The_same_climb_is_free_while_the_server_confirms_ground_under_each_step()
        {
            var validator = Started(Vector3.zero, new FakeProbe { Ground = true, Below = 0.05f });

            for (var i = 1; i <= 40; i++)
                Assert.IsTrue(validator.Validate(new Vector3(0f, 0.6f * i, 0.6f * i), 0.1d * i, Walk).Accepted, "sample " + i);
        }

        [Test]
        public void Ground_further_below_than_the_contact_tolerance_is_not_contact()
        {
            var tuning = new MovementTuning();
            var probe = new FakeProbe { Ground = true, Below = tuning.groundContactTolerance + 1f };
            var validator = Started(Vector3.zero, probe);

            var rejected = false;
            for (var i = 1; i <= 40 && !rejected; i++)
                rejected = !validator.Validate(new Vector3(0f, 0.6f * i, 0.6f * i), 0.1d * i, Walk).Accepted;
            Assert.IsTrue(rejected);
        }

        [Test]
        public void A_grounded_claim_gliding_level_in_the_air_is_hovering()
        {
            var validator = Started(new Vector3(0f, 8f, 0f), new FakeProbe { Ground = false });

            MovementVerdict verdict = default;
            for (var i = 1; i <= 15; i++)
            {
                verdict = validator.Validate(new Vector3(0f, 8f, 0.4f * i), 0.1d * i, Walk);
                if (!verdict.Accepted) break;
            }

            Assert.IsFalse(verdict.Accepted);
            Assert.AreEqual(MovementViolation.Hover, verdict.Violation);
        }

        [Test]
        public void An_honest_stale_grounded_claim_just_after_leaving_a_ledge_is_accepted()
        {
            var probe = new FakeProbe { Ground = true };
            var validator = Started(Vector3.zero, probe);

            probe.Ground = false;
            Assert.IsTrue(validator.Validate(new Vector3(0f, -0.2f, 0.5f), 0.1d, Walk).Accepted);
            Assert.IsTrue(validator.Validate(new Vector3(0f, -0.7f, 1.0f), 0.2d, LocomotionStateId.Fall).Accepted);
        }

        [Test]
        public void Only_grounded_claims_are_probed()
        {
            var probe = new FakeProbe();
            var validator = Started(Vector3.zero, probe);
            probe.Probes = 0;

            validator.Validate(new Vector3(0f, 1f, 0f), 0.1d, LocomotionStateId.Jump);
            validator.Validate(new Vector3(0f, 1.5f, 0f), 0.2d, LocomotionStateId.Fall);

            Assert.AreEqual(0, probe.Probes);
        }

        // ---- climb cap ----

        [Test]
        public void A_climb_up_to_the_highest_ledge_is_accepted()
        {
            var validator = Started(Vector3.zero, new FakeProbe());
            var top = new ClimbSettings().climbMaxHeight;

            for (var i = 1; i <= 6; i++)
                Assert.IsTrue(validator.Validate(new Vector3(0f, top * i / 6f, 0f), 0.1d * i, LocomotionStateId.Climb).Accepted, "sample " + i);
        }

        [Test]
        public void A_climb_claim_cannot_keep_rising_past_the_highest_ledge()
        {
            var validator = Started(Vector3.zero, new FakeProbe());

            var rejected = false;
            for (var i = 1; i <= 20 && !rejected; i++)
            {
                var verdict = validator.Validate(new Vector3(0f, 0.5f * i, 0f), 0.1d * i, LocomotionStateId.Climb);
                rejected = !verdict.Accepted;
                if (rejected) Assert.AreEqual(MovementViolation.Flying, verdict.Violation);
            }
            Assert.IsTrue(rejected, "a climb claim rose without a ceiling");
        }

        [Test]
        public void A_climb_claim_above_the_airborne_ceiling_is_rejected_whatever_the_ledge_height()
        {
            var validator = Started(Vector3.zero, new FakeProbe { Ground = false }, Walk);
            var limits = Limits();

            validator.Validate(new Vector3(0f, limits.MaxAirborneRise - 0.1f, 0f), 1d, LocomotionStateId.Jump);
            var rejected = false;
            for (var i = 1; i <= 8 && !rejected; i++)
                rejected = !validator.Validate(new Vector3(0f, limits.MaxAirborneRise + 0.5f * i, 0f), 1d + 0.1d * i, LocomotionStateId.Climb).Accepted;
            Assert.IsTrue(rejected);
        }

        // ---- sampling a body that does not move ----

        [Test]
        public void A_body_hanging_still_in_the_air_is_flagged_without_any_new_position()
        {
            var validator = Started(new Vector3(0f, 5f, 0f), new FakeProbe { Ground = false }, LocomotionStateId.Fall);
            var tuning = new MovementTuning();

            Assert.IsTrue(validator.Hold(0.5d, LocomotionStateId.Fall).Accepted);
            var verdict = validator.Hold(tuning.hoverGraceSeconds + 0.6d, LocomotionStateId.Fall);

            Assert.AreEqual(MovementOutcome.Rejected, verdict.Outcome);
            Assert.AreEqual(MovementViolation.Hover, verdict.Violation);
            Assert.AreEqual(new Vector3(0f, 5f, 0f), verdict.Position);
            Assert.IsTrue(validator.IsCorrecting);
        }

        [Test]
        public void A_still_body_claiming_to_stand_with_no_ground_under_it_is_flagged()
        {
            var validator = Started(new Vector3(0f, 5f, 0f), new FakeProbe { Ground = false }, Walk);

            validator.Hold(0.1d, Walk);
            Assert.IsFalse(validator.Hold(1.5d, Walk).Accepted);
        }

        [Test]
        public void A_still_body_standing_on_ground_is_never_flagged()
        {
            var validator = Started(Vector3.zero, new FakeProbe { Ground = true });

            for (var i = 1; i <= 100; i++)
                Assert.IsTrue(validator.Hold(0.5d * i, Walk).Accepted, "tick " + i);
        }

        [Test]
        public void Holding_does_not_credit_time_towards_the_next_move()
        {
            var validator = Started(Vector3.zero, new FakeProbe { Ground = true });
            for (var i = 1; i <= 20; i++) validator.Hold(0.1d * i, Walk);

            // The credit is the time since the last accepted move (capped), not the holds in between: 12 m in
            // 2 s is within sprint speed, an immediate further 18 m is not.
            Assert.IsTrue(validator.Validate(new Vector3(0f, 0f, 12f), 2d, Walk).Accepted);
            Assert.IsFalse(validator.Validate(new Vector3(0f, 0f, 30f), 2.05d, Walk).Accepted);
        }

        // ---- unknown state ----

        [Test]
        public void An_unknown_state_counts_as_airborne_for_the_hover_rule()
        {
            var validator = Started(new Vector3(0f, 2f, 0f), new FakeProbe { Ground = false }, Walk);

            MovementVerdict verdict = default;
            for (var i = 1; i <= 15; i++)
            {
                verdict = validator.Validate(new Vector3(0f, 2f, 0.3f * i), 0.1d * i, null);
                if (!verdict.Accepted) break;
            }

            Assert.IsFalse(verdict.Accepted);
            Assert.AreEqual(MovementViolation.Hover, verdict.Violation);
        }

        [Test]
        public void A_still_body_with_no_published_state_and_no_ground_under_it_is_flagged_as_hovering()
        {
            var validator = Started(new Vector3(0f, 2f, 0f), new FakeProbe { Ground = false }, Walk);

            validator.Hold(0.1d, null);
            Assert.IsFalse(validator.Hold(1.5d, null).Accepted);
        }

        // ---- T5d: placement never strikes ----

        [Test]
        public void A_silent_client_is_never_struck_for_a_placement_and_the_slot_is_resent_periodically()
        {
            var validator = new MovementValidator(Limits());
            var slot = new Vector3(4f, 0f, 0f);
            validator.PlaceAt(slot, 0d);
            var tuning = new MovementTuning();

            var resends = 0;
            for (var i = 1; i <= 240; i++)
            {
                // The body never moves from where the server spawned it: the owner is still loading.
                var verdict = validator.Validate(Vector3.zero, 0.5d * i, Walk);
                Assert.AreNotEqual(MovementOutcome.Rejected, verdict.Outcome, "strike at " + 0.5d * i);
                if (verdict.Outcome == MovementOutcome.Resend) resends++;
            }

            Assert.GreaterOrEqual(resends, 120d / tuning.placementResendSeconds - 2);
            Assert.IsTrue(validator.IsCorrecting);
            Assert.IsTrue(validator.Validate(slot, 121d, Walk).Accepted, "the owner lands whenever it finishes loading");
        }

        [Test]
        public void A_client_that_moves_elsewhere_after_the_placement_wait_is_corrected_and_struck_like_any_other()
        {
            var validator = new MovementValidator(Limits());
            validator.PlaceAt(new Vector3(4f, 0f, 0f), 0d);
            var tuning = new MovementTuning();

            validator.Validate(Vector3.zero, 0.1d, Walk);
            var t = tuning.placementTimeoutSeconds + 0.5d;
            Assert.AreEqual(MovementOutcome.Resend, validator.Validate(new Vector3(0f, 0f, 2f), t, Walk).Outcome);
            var struck = validator.Validate(new Vector3(0f, 0f, 3f), t + tuning.correctionTimeoutSeconds + 0.1d, Walk);

            Assert.AreEqual(MovementOutcome.Rejected, struck.Outcome);
            Assert.AreEqual(MovementViolation.CorrectionIgnored, struck.Violation);
        }

        // ---- T5d: null state on solid ground ----

        [Test]
        public void A_still_body_on_confirmed_ground_with_no_published_state_is_not_hovering()
        {
            var validator = Started(new Vector3(0f, 2f, 0f), new FakeProbe { Ground = true, Below = 0.05f }, Walk);

            for (var i = 1; i <= 40; i++)
                Assert.IsTrue(validator.Hold(0.5d * i, null).Accepted, "tick " + i);
        }

        [Test]
        public void A_walking_body_on_confirmed_ground_with_no_published_state_is_not_hovering()
        {
            var validator = Started(Vector3.zero, new FakeProbe { Ground = true, Below = 0.05f }, Walk);

            for (var i = 1; i <= 40; i++)
                Assert.IsTrue(validator.Validate(new Vector3(0f, 0f, 0.3f * i), 0.1d * i, null).Accepted, "sample " + i);
        }

        [Test]
        public void A_body_hanging_in_the_air_with_no_published_state_is_still_flagged()
        {
            var validator = Started(new Vector3(0f, 5f, 0f), new FakeProbe { Ground = false }, Walk);

            validator.Hold(0.1d, null);
            var verdict = validator.Hold(1.5d, null);

            Assert.AreEqual(MovementOutcome.Rejected, verdict.Outcome);
            Assert.AreEqual(MovementViolation.Hover, verdict.Violation);
        }

        [Test]
        public void No_published_state_over_ground_does_not_lift_the_rise_ceiling()
        {
            var validator = Started(Vector3.zero, new FakeProbe { Ground = true, Below = 0.05f }, Walk);

            var rejected = false;
            for (var i = 1; i <= 60 && !rejected; i++)
            {
                var verdict = validator.Validate(new Vector3(0f, 0.6f * i, 0.6f * i), 0.1d * i, null);
                rejected = !verdict.Accepted;
                if (rejected) Assert.AreEqual(MovementViolation.Flying, verdict.Violation);
            }
            Assert.IsTrue(rejected, "withholding the state climbed past the airborne ceiling");
        }

        // ---- T5d: a stalled link is not a hover ----

        [Test]
        public void An_airborne_link_stall_with_no_fresh_state_does_not_trip_hover_within_the_stall_credit()
        {
            var validator = Started(new Vector3(0f, 5f, 0f), new FakeProbe { Ground = false }, LocomotionStateId.Fall);
            Assert.Greater(new MovementTuning().hoverStallCreditSeconds, 4d);

            for (var i = 1; i <= 16; i++)
                Assert.IsTrue(validator.Hold(0.25d * i, LocomotionStateId.Fall, false).Accepted, "stalled tick " + i);
        }

        [Test]
        public void A_genuine_hover_with_fresh_state_arriving_is_flagged_after_the_grace()
        {
            var validator = Started(new Vector3(0f, 5f, 0f), new FakeProbe { Ground = false }, LocomotionStateId.Fall);

            Assert.IsTrue(validator.Hold(0.5d, LocomotionStateId.Fall, true).Accepted);
            var verdict = validator.Hold(1.6d, LocomotionStateId.Fall, true);

            Assert.AreEqual(MovementViolation.Hover, verdict.Violation);
        }

        [Test]
        public void A_link_that_stays_silent_past_the_stall_credit_is_judged_again()
        {
            var validator = Started(new Vector3(0f, 5f, 0f), new FakeProbe { Ground = false }, LocomotionStateId.Fall);

            MovementVerdict verdict = default;
            for (var i = 1; i <= 80 && verdict.Outcome == MovementOutcome.Accepted; i++)
                verdict = validator.Hold(0.25d * i, LocomotionStateId.Fall, false);

            Assert.AreEqual(MovementViolation.Hover, verdict.Violation, "a hover hidden behind withheld updates was never caught");
        }

        [Test]
        public void The_hover_clock_resumes_where_the_stall_left_it_when_fresh_state_returns()
        {
            var validator = Started(new Vector3(0f, 5f, 0f), new FakeProbe { Ground = false }, LocomotionStateId.Fall);

            for (var i = 1; i <= 16; i++) validator.Hold(0.25d * i, LocomotionStateId.Fall, false);
            Assert.IsTrue(validator.Hold(4.5d, LocomotionStateId.Fall, true).Accepted);
            Assert.IsFalse(validator.Hold(5.7d, LocomotionStateId.Fall, true).Accepted);
        }

        // ---- the real cadence: 30 Hz ticks, an owner beat every 0.25 s ----

        // Runs ticks through LinkFreshness the way NetworkMovementValidation does. A beat lands on the first
        // tick at or after each 0.25 s while beatsUntil has not passed.
        private static MovementVerdict RunCadence(double beatsUntil, double seconds)
        {
            var tuning = new MovementTuning();
            var validator = Started(new Vector3(0f, 5f, 0f), new FakeProbe { Ground = false }, LocomotionStateId.Fall);
            var link = new LinkFreshness(tuning.linkStaleAfterSeconds);
            var updates = 0;
            var nextBeat = 0.25d;
            MovementVerdict verdict = default;
            for (var i = 1; i <= (int)(seconds * 30d) && verdict.Outcome == MovementOutcome.Accepted; i++)
            {
                var now = i / 30d;
                if (now >= nextBeat && now <= beatsUntil) { updates++; nextBeat += 0.25d; }
                verdict = validator.Hold(now, LocomotionStateId.Fall, link.Observe(updates, now));
            }
            return verdict;
        }

        [Test]
        public void A_hover_with_beats_arriving_at_the_real_cadence_is_flagged_near_the_grace()
        {
            var verdict = RunCadence(beatsUntil: 100d, seconds: 2d);

            Assert.AreEqual(MovementViolation.Hover, verdict.Violation);
        }

        [Test]
        public void A_real_stall_with_no_beats_for_a_second_and_a_half_is_still_forgiven()
        {
            var verdict = RunCadence(beatsUntil: 0.25d, seconds: 1.75d);

            Assert.AreEqual(MovementOutcome.Accepted, verdict.Outcome);
        }
    }
}

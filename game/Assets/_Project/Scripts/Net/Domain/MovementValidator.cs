using HexFall.Player.Locomotion;
using UnityEngine;

namespace HexFall.Net
{
    public enum MovementViolation { None, HorizontalSpeed, VerticalSpeed, TeleportRange, TeleportCooldown, Flying, Hover, CorrectionIgnored }

    // What the caller does with a sample.
    //  Accepted: nothing, the sample is the new baseline.
    //  Rejected: a new incident: count a strike and send the owner back to Position.
    //  Ignored:  a correction is in flight; the sample is neither judged nor counted.
    //  Resend:   the correction did not land in time; send it again to Position, no strike.
    public enum MovementOutcome { Accepted, Rejected, Ignored, Resend }

    // Accept, or reject with the position the owner must go back to (the last accepted one).
    public readonly struct MovementVerdict
    {
        public MovementVerdict(bool accepted, Vector3 position, MovementViolation violation)
            : this(accepted ? MovementOutcome.Accepted : MovementOutcome.Rejected, position, violation)
        {
        }

        public MovementVerdict(MovementOutcome outcome, Vector3 position, MovementViolation violation)
        {
            Outcome = outcome;
            Position = position;
            Violation = violation;
        }

        public MovementOutcome Outcome { get; }
        public bool Accepted => Outcome == MovementOutcome.Accepted;
        // The accepted position: the sample itself when accepted, the last accepted one otherwise.
        public Vector3 Position { get; }
        public MovementViolation Violation { get; }
    }

    // Judges one player's replicated positions against what the owner's locomotion can do (DD-024). Pure:
    // the caller feeds it samples and declarations with a clock.
    //  - The first sample, and any Reset (server-initiated placement), is accepted unconditionally.
    //  - Each later sample is held to the planar speed of the claimed state and the vertical speed, over the
    //    time since the last accepted sample, clamped to [minSampleSeconds, maxGapSeconds]: a duplicate or
    //    backwards timestamp counts as the minimum interval, and a long silence credits at most maxGapSeconds.
    //  - Movement beyond that allowance is not free: it spends an error budget of positionSlack metres that
    //    refills at errorRecoveryPerSecond. One lag spike fits; sustained over-speed empties it in a few samples.
    //  - A state's limit stays valid for stateGraceSeconds after it is left (a slide decelerating into a crouch).
    //  - Altitude: while the claim is airborne (or unknown, which counts as airborne) the body may be at most
    //    MaxAirborneRise above where it last stood on confirmed ground (jump, or the highest launch). While
    //    airborne it must also make progress: staying inside hoverBandMeters of where it last moved for
    //    hoverGraceSeconds is hovering. Hold judges that clock for a body whose position did not change.
    //  - Ground is confirmed by the server, not claimed: with an IGroundProbe a Grounded/Crouch/Slide claim only
    //    counts as standing when the probe finds ground within groundContactTolerance under the position; only
    //    then does the altitude reference move up. A grounded claim the probe cannot confirm is judged as
    //    airborne (rise ceiling, hover), so it cannot climb or glide. Without a probe the claim is trusted.
    //  - A Climb claim is scripted and exempt from hover, but rises at most MaxClimbRise (the highest ledge the
    //    climb system grabs plus the error budget) above where it began and never above the airborne ceiling
    //    plus that rise; it does not move the altitude reference, the ground confirmed afterwards does.
    //  - A discontinuous move is accepted only when the owner declared it (DeclareTeleport; the caller has
    //    already checked it against the registered rune circles, see TeleportAuthorizer), the sample lands
    //    on the declared destination, it is within teleportMaxRange of the last accepted position and the
    //    previous accepted teleport is at least teleportMinCooldown old. A declaration covers one arrival.
    //  - The server places a player itself (PlaceAt, the spawn slot): that opens a correction towards the slot
    //    with a longer first wait, so the owner's own placement lands on it without a declaration or a strike.
    //  - A rejection opens one correction: the baseline stays at the last accepted position (the target the
    //    owner is sent to), further samples are Ignored until one lands within correctionLandTolerance of it,
    //    so one incident is one strike. A correction that does not land within correctionTimeoutSeconds is
    //    resent once without a strike; if that times out too the owner is defying it and it is a new incident.
    public sealed class MovementValidator
    {
        private readonly MovementLimits _limits;
        private readonly IGroundProbe _probe;
        private Vector3 _lastPosition;
        private double _lastTime;
        private bool _hasBaseline;
        private float _debt;

        private bool _hasIntent;
        private Vector3 _intentDestination;
        private double _intentTime;

        private bool _hasTeleported;
        private double _lastTeleportTime;

        private float _recentLimit;
        private double _recentLimitUntil;

        private float _groundY;
        private bool _wasAirborne;
        private float _anchorY;
        private double _progressTime;

        private bool _climbing;
        private float _climbBaseY;

        private bool _correcting;
        private Vector3 _correctionTarget;
        private double _correctionTime;
        private float _correctionWindow;
        private bool _correctionResent;

        // A server placement waits for the owner without ever striking while the client is silent. "Moved" means
        // the sampled body has been somewhere else than where it first was after the placement: it is loaded and
        // running, so a placement it ignores is judged like any correction.
        private bool _placing;
        private bool _placementSeen;
        private Vector3 _placementFirst;
        private bool _placementMoved;

        private double _lastHoldTime;
        private float _stallCredit;

        // probe confirms grounded claims against the level (see class comment); null trusts them.
        public MovementValidator(MovementLimits limits, IGroundProbe probe = null)
        {
            _limits = limits;
            _probe = probe;
        }

        public bool HasBaseline => _hasBaseline;
        public Vector3 LastAccepted => _lastPosition;
        // True from a rejection until the owner lands on the correction target (or the player is placed).
        // The caller keeps feeding samples while this is set, even if the position does not change, so a
        // dropped correction times out and is resent.
        public bool IsCorrecting => _correcting;

        // Takes position as the new baseline without judging it: the first spawn placement, or a move the
        // server made itself. Pending declarations, corrections, the error budget, the altitude reference and
        // the speed memory of earlier states are dropped; the teleport cooldown is left alone, a placement is
        // not a teleport the player spent.
        public void Reset(Vector3 position, double time)
        {
            _lastPosition = position;
            _lastTime = time;
            _hasBaseline = true;
            _hasIntent = false;
            _recentLimit = 0f;
            _debt = 0f;
            _groundY = position.y;
            _wasAirborne = false;
            _climbing = false;
            _correcting = false;
            _placing = false;
            _lastHoldTime = time;
            _stallCredit = _limits.Tuning.hoverStallCreditSeconds;
        }

        // The server puts the player at position (its spawn slot): the baseline is the slot and a correction
        // towards it opens, without a strike. Samples elsewhere are ignored until the owner lands on the slot
        // (its own placement does). After placementTimeoutSeconds the slot is sent to it, then again every
        // placementResendSeconds, and never counts a strike while the body has not moved (the client is still
        // loading). Once the body is seen moving elsewhere the placement is judged like any correction.
        public void PlaceAt(Vector3 position, double time)
        {
            Reset(position, time);
            _correcting = true;
            _correctionTarget = position;
            _correctionTime = time;
            _correctionWindow = _limits.Tuning.placementTimeoutSeconds;
            _correctionResent = false;
            _placing = true;
            _placementSeen = false;
            _placementMoved = false;
        }

        // The owner announced a discontinuous move to destination (a rune-circle teleport or its spawn
        // placement). It is honoured when a sample arrives there within the declaration's lifetime. While a
        // correction is pending nothing is honoured: the owner is about to be sent back.
        public void DeclareTeleport(Vector3 destination, double time)
        {
            if (_correcting) return;
            _hasIntent = true;
            _intentDestination = destination;
            _intentTime = time;
        }

        public MovementVerdict Validate(Vector3 position, double time, LocomotionStateId? state)
        {
            if (!_hasBaseline)
            {
                Reset(position, time);
                EffectiveLimit(state, time);
                return new MovementVerdict(true, position, MovementViolation.None);
            }

            if (_correcting) return JudgeCorrection(position, time);

            if (_hasIntent && time - _intentTime > _limits.TeleportIntentLifetime) _hasIntent = false;

            var tuning = _limits.Tuning;
            if (_hasIntent && Vector3.Distance(position, _intentDestination) <= tuning.teleportArrivalTolerance)
            {
                _hasIntent = false;
                return JudgeTeleport(position, time);
            }

            var seconds = (float)System.Math.Min(System.Math.Max(time - _lastTime, tuning.minSampleSeconds), tuning.maxGapSeconds);
            var limit = EffectiveLimit(state, time);

            var offset = position - _lastPosition;
            var planar = Mathf.Sqrt(offset.x * offset.x + offset.z * offset.z);
            var horizontalExcess = Mathf.Max(0f, planar - limit * (1f + tuning.speedTolerance) * seconds);

            var vertical = offset.y;
            var verticalLimit = vertical >= 0f ? _limits.MaxAscentSpeed : _limits.MaxDescentSpeed;
            var verticalExcess = Mathf.Max(0f, Mathf.Abs(vertical) - verticalLimit * (1f + tuning.speedTolerance) * seconds);
            // Standing on something, the body can only rise as fast as the ground slopes.
            if (vertical > 0f && state != LocomotionStateId.Climb && MovementLimits.IsGroundedClaim(state))
                verticalExcess = Mathf.Max(verticalExcess, vertical - planar * tuning.groundedSlope);

            // The budget refills with time, then pays for this sample's excess.
            var debt = Mathf.Max(0f, _debt - tuning.errorRecoveryPerSecond * seconds) + horizontalExcess + verticalExcess;
            if (debt > tuning.positionSlack)
                return Reject(verticalExcess > horizontalExcess ? MovementViolation.VerticalSpeed : MovementViolation.HorizontalSpeed, time);

            var confirmed = ConfirmsGround(position, state);
            var airborne = IsAirborne(state, confirmed);
            if (airborne && position.y - _groundY > _limits.MaxAirborneRise)
                return Reject(MovementViolation.Flying, time);

            var climbing = state == LocomotionStateId.Climb;
            var climbBase = _climbing ? _climbBaseY : _lastPosition.y;
            if (climbing && (position.y - climbBase > _limits.MaxClimbRise ||
                             position.y - _groundY > _limits.MaxAirborneRise + _limits.MaxClimbRise))
                return Reject(MovementViolation.Flying, time);

            if (HoverViolated(HoverAirborne(position, state, airborne), position.y, time))
                return Reject(MovementViolation.Hover, time);

            _debt = debt;
            _climbing = climbing;
            _climbBaseY = climbBase;
            if (confirmed) _groundY = position.y;
            return Accept(position, time);
        }

        // The body did not move since the last sample (the caller skips unchanged positions so a quiet link is
        // not read as a long stride). Nothing is credited towards the next move: only the hover clock runs, on
        // the last accepted position. While a correction is pending the caller must keep calling Validate.
        // freshState: the owner's replicated state (any of it, even an idle heartbeat) changed since the last
        // call. When it did not, nothing arrived at all, which is a stalled link and not a body hanging in the
        // air: the hover clock is held for up to hoverStallCreditSeconds per airborne spell, so an honest stall
        // is forgiven but withholding updates only delays the verdict.
        public MovementVerdict Hold(double time, LocomotionStateId? state, bool freshState = true)
        {
            if (!_hasBaseline) return new MovementVerdict(true, _lastPosition, MovementViolation.None);
            var elapsed = System.Math.Max(0d, time - _lastHoldTime);
            _lastHoldTime = time;
            if (_correcting) return new MovementVerdict(MovementOutcome.Ignored, _correctionTarget, MovementViolation.None);

            var airborne = HoverAirborne(_lastPosition, state, IsAirborne(state, ConfirmsGround(_lastPosition, state)));
            if (!freshState && airborne && _wasAirborne && _stallCredit > 0f)
            {
                var forgiven = System.Math.Min(elapsed, _stallCredit);
                _progressTime += forgiven;
                _stallCredit -= (float)forgiven;
            }
            if (HoverViolated(airborne, _lastPosition.y, time)) return Reject(MovementViolation.Hover, time);
            return new MovementVerdict(true, _lastPosition, MovementViolation.None);
        }

        // A grounded claim (Grounded, Crouch, Slide) is confirmed when ground lies within groundContactTolerance
        // under the position. Climb and airborne claims are not ground claims. No probe: the claim stands.
        private bool ConfirmsGround(Vector3 position, LocomotionStateId? state)
        {
            if (state == null || state == LocomotionStateId.Climb || !MovementLimits.IsGroundedClaim(state)) return false;
            return _probe == null || ProbeFindsGround(position);
        }

        private bool ProbeFindsGround(Vector3 position)
        {
            var found = _probe.Probe(position);
            return found.Hit && position.y - found.GroundY <= _limits.Tuning.groundContactTolerance;
        }

        // The hover rule's view of airborne. An unpublished or unknown state counts as airborne for the rise
        // ceiling, but for hover a server-confirmed ground contact beneath the body is enough to stand on: a
        // still player who has not published yet is not hovering. It does not move the altitude reference.
        private bool HoverAirborne(Vector3 position, LocomotionStateId? state, bool airborne) =>
            airborne && !(state == null && _probe != null && ProbeFindsGround(position));

        // Unknown state, a jump or a fall, and a grounded claim the server could not confirm.
        private static bool IsAirborne(LocomotionStateId? state, bool groundConfirmed) =>
            state == null || state == LocomotionStateId.Jump || state == LocomotionStateId.Fall ||
            (state != LocomotionStateId.Climb && !groundConfirmed);

        // Airborne, the body must leave a hoverBandMeters band within hoverGraceSeconds. Tracks that clock;
        // true when it ran out.
        private bool HoverViolated(bool airborne, float y, double time)
        {
            if (!airborne)
            {
                _wasAirborne = false;
                return false;
            }

            var tuning = _limits.Tuning;
            if (!_wasAirborne || Mathf.Abs(y - _anchorY) >= tuning.hoverBandMeters)
            {
                _anchorY = y;
                _progressTime = time;
                _stallCredit = tuning.hoverStallCreditSeconds;
            }
            else if (time - _progressTime > tuning.hoverGraceSeconds)
            {
                return true;
            }

            _wasAirborne = true;
            return false;
        }

        private MovementVerdict JudgeTeleport(Vector3 position, double time)
        {
            if (Vector3.Distance(_lastPosition, position) > _limits.TeleportMaxRange)
                return Reject(MovementViolation.TeleportRange, time);
            if (_hasTeleported && time - _lastTeleportTime < _limits.TeleportMinCooldown)
                return Reject(MovementViolation.TeleportCooldown, time);

            _hasTeleported = true;
            _lastTeleportTime = time;
            // A teleport lands on the ground of its destination (rune circles): the altitude reference moves with it.
            _groundY = position.y;
            _wasAirborne = false;
            return Accept(position, time);
        }

        // While a correction is pending the owner's own samples are expected to be stale (still in flight).
        private MovementVerdict JudgeCorrection(Vector3 position, double time)
        {
            var tuning = _limits.Tuning;
            if (_placing) TrackPlacement(position);
            if (Vector3.Distance(position, _correctionTarget) <= tuning.correctionLandTolerance)
            {
                _correcting = false;
                _recentLimit = 0f;
                _wasAirborne = false;
                return Accept(position, time);
            }

            if (time - _correctionTime < _correctionWindow)
                return new MovementVerdict(MovementOutcome.Ignored, _correctionTarget, MovementViolation.None);

            _correctionTime = time;
            if (_placing && !_placementMoved)
            {
                // A silent owner is still loading: ask again later, never strike.
                _correctionWindow = tuning.placementResendSeconds;
                return new MovementVerdict(MovementOutcome.Resend, _correctionTarget, MovementViolation.None);
            }

            _correctionWindow = tuning.correctionTimeoutSeconds;
            if (!_correctionResent)
            {
                _correctionResent = true;
                return new MovementVerdict(MovementOutcome.Resend, _correctionTarget, MovementViolation.None);
            }

            _correctionResent = false;
            return new MovementVerdict(MovementOutcome.Rejected, _correctionTarget, MovementViolation.CorrectionIgnored);
        }

        private void TrackPlacement(Vector3 position)
        {
            if (!_placementSeen)
            {
                _placementSeen = true;
                _placementFirst = position;
            }
            else if (position != _placementFirst)
            {
                _placementMoved = true;
            }
        }

        // The planar limit of the claimed state, or of a faster state claimed within the grace.
        private float EffectiveLimit(LocomotionStateId? state, double time)
        {
            var limit = _limits.HorizontalSpeed(state);
            var remembered = time <= _recentLimitUntil ? _recentLimit : 0f;
            if (limit >= remembered || time > _recentLimitUntil)
            {
                _recentLimit = limit;
                _recentLimitUntil = time + _limits.Tuning.stateGraceSeconds;
            }
            return Mathf.Max(limit, remembered);
        }

        private MovementVerdict Accept(Vector3 position, double time)
        {
            _lastPosition = position;
            _lastTime = time;
            _lastHoldTime = time;
            return new MovementVerdict(true, position, MovementViolation.None);
        }

        // Opens the correction: the baseline is already the last accepted position, which is the target.
        // The altitude reference and the error budget are kept, so being sent back does not hand out a
        // fresh allowance.
        private MovementVerdict Reject(MovementViolation violation, double time)
        {
            _correcting = true;
            _correctionTarget = _lastPosition;
            _correctionTime = time;
            _correctionWindow = _limits.Tuning.correctionTimeoutSeconds;
            _correctionResent = false;
            _hasIntent = false;
            return new MovementVerdict(MovementOutcome.Rejected, _lastPosition, violation);
        }
    }
}

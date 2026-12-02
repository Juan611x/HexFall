using HexFall.Player.Locomotion;
using UnityEngine;

namespace HexFall.Net
{
    public enum MovementViolation { None, HorizontalSpeed, VerticalSpeed, TeleportRange, TeleportCooldown }

    // Accept, or Reject with the position the owner must go back to (the last accepted one).
    public readonly struct MovementVerdict
    {
        public MovementVerdict(bool accepted, Vector3 position, MovementViolation violation)
        {
            Accepted = accepted;
            Position = position;
            Violation = violation;
        }

        public bool Accepted { get; }
        // The accepted position: the sample itself when accepted, the last accepted one when rejected.
        public Vector3 Position { get; }
        public MovementViolation Violation { get; }
    }

    // Judges one player's replicated positions against what the owner's locomotion can do (DD-024). Pure:
    // the caller feeds it samples and declarations with a clock.
    //  - The first sample, and any Reset (server-initiated placement), is accepted unconditionally.
    //  - Each later sample must fit the planar speed of the claimed state and the vertical speed, over the
    //    time since the last accepted sample. That time is clamped to [minSampleSeconds, maxGapSeconds]:
    //    a duplicate or backwards timestamp counts as the minimum interval, and a long silence (a lag spike,
    //    or standing still) credits at most maxGapSeconds, so silence never banks distance.
    //  - A state's limit stays valid for stateGraceSeconds after it is left (a slide decelerating into a crouch).
    //  - A discontinuous move is accepted only when the owner declared it (DeclareTeleport), the sample lands
    //    on the declared destination, it is within teleportMaxRange of the last accepted position and the
    //    previous accepted teleport is at least teleportMinCooldown old. A declaration covers one arrival.
    // A rejected sample leaves the baseline (position and time) untouched.
    public sealed class MovementValidator
    {
        private readonly MovementLimits _limits;
        private Vector3 _lastPosition;
        private double _lastTime;
        private bool _hasBaseline;

        private bool _hasIntent;
        private Vector3 _intentDestination;
        private double _intentTime;

        private bool _hasTeleported;
        private double _lastTeleportTime;

        private float _recentLimit;
        private double _recentLimitUntil;

        public MovementValidator(MovementLimits limits)
        {
            _limits = limits;
        }

        public bool HasBaseline => _hasBaseline;
        public Vector3 LastAccepted => _lastPosition;

        // Takes position as the new baseline without judging it: the first spawn placement, or a move the
        // server made itself. Pending declarations and the speed memory of earlier states are dropped; the
        // teleport cooldown is left alone, a placement is not a teleport the player spent.
        public void Reset(Vector3 position, double time)
        {
            _lastPosition = position;
            _lastTime = time;
            _hasBaseline = true;
            _hasIntent = false;
            _recentLimit = 0f;
        }

        // The owner announced a discontinuous move to destination (a rune-circle teleport or its spawn
        // placement). It is honoured when a sample arrives there within the declaration's lifetime.
        public void DeclareTeleport(Vector3 destination, double time)
        {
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
            if (planar > limit * (1f + tuning.speedTolerance) * seconds + tuning.positionSlack)
                return Reject(MovementViolation.HorizontalSpeed);

            var vertical = offset.y;
            var verticalLimit = vertical >= 0f ? _limits.MaxAscentSpeed : _limits.MaxDescentSpeed;
            if (Mathf.Abs(vertical) > verticalLimit * (1f + tuning.speedTolerance) * seconds + tuning.positionSlack)
                return Reject(MovementViolation.VerticalSpeed);

            return Accept(position, time);
        }

        private MovementVerdict JudgeTeleport(Vector3 position, double time)
        {
            if (Vector3.Distance(_lastPosition, position) > _limits.TeleportMaxRange)
                return Reject(MovementViolation.TeleportRange);
            if (_hasTeleported && time - _lastTeleportTime < _limits.TeleportMinCooldown)
                return Reject(MovementViolation.TeleportCooldown);

            _hasTeleported = true;
            _lastTeleportTime = time;
            return Accept(position, time);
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
            return new MovementVerdict(true, position, MovementViolation.None);
        }

        private MovementVerdict Reject(MovementViolation violation) => new MovementVerdict(false, _lastPosition, violation);
    }
}

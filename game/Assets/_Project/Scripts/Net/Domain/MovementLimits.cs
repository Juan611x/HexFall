using System;
using HexFall.Player.Locomotion;
using UnityEngine;

namespace HexFall.Net
{
    // Tunables of the server-side movement check that are not part of the motor tuning: how forgiving it is
    // towards latency and jitter, and the teleport rules. Serializable so the adapter can expose them.
    [Serializable]
    public sealed class MovementTuning
    {
        [Tooltip("Fraction of extra speed allowed on top of each state's limit, for latency and jitter.")]
        public float speedTolerance = 0.25f;
        [Tooltip("Metres of position error allowed on top of the speed allowance (a single sample, so lag spikes and interpolation do not trip the check).")]
        public float positionSlack = 0.5f;
        [Tooltip("Longest interval, in seconds, a sample can be credited for. A longer silence (packet gap, standing still) earns no more than this.")]
        public float maxGapSeconds = 1f;
        [Tooltip("Interval, in seconds, assumed for a sample whose time is not after the last accepted one.")]
        public float minSampleSeconds = 0.02f;
        [Tooltip("Seconds a faster state's speed limit stays valid after the state is left (the body is still decelerating).")]
        public float stateGraceSeconds = 0.5f;
        [Tooltip("Highest launch apex, in metres, a rune circle may give. Sets the fastest legitimate ascent.")]
        public float maxLaunchHeight = 12f;
        [Tooltip("Furthest a declared teleport may move the player, in metres.")]
        public float teleportMaxRange = 60f;
        [Tooltip("Shortest time, in seconds, between two accepted teleports. Slightly under the rune circle gate cooldown (0.5 s).")]
        public float teleportMinCooldown = 0.4f;
        [Tooltip("How close, in metres, the sampled position must be to the declared destination.")]
        public float teleportArrivalTolerance = 0.25f;
        [Tooltip("Seconds a teleport declaration waits for the matching position before it is dropped.")]
        public float teleportIntentLifetime = 1f;
    }

    // The numbers the validator judges movement by, derived from the owner's motor tuning so they follow it
    // when it is retuned.
    public sealed class MovementLimits
    {
        private readonly float _walkLimit;
        private readonly float _crouchLimit;
        private readonly float _airLimit;

        private MovementLimits(MovementTuning tuning, float walk, float crouch, float air, float ascent, float descent)
        {
            Tuning = tuning;
            _walkLimit = walk;
            _crouchLimit = crouch;
            _airLimit = air;
            MaxAscentSpeed = ascent;
            MaxDescentSpeed = descent;
        }

        public MovementTuning Tuning { get; }
        public float MaxAscentSpeed { get; }
        public float MaxDescentSpeed { get; }
        public float TeleportMaxRange => Tuning.teleportMaxRange;
        public float TeleportMinCooldown => Tuning.teleportMinCooldown;
        public float TeleportIntentLifetime => Tuning.teleportIntentLifetime;

        public static MovementLimits From(LocomotionSettings motor, MovementTuning tuning)
        {
            var gravity = Mathf.Abs(motor.gravity);
            var jump = Mathf.Sqrt(2f * gravity * motor.jumpHeight);
            var launch = Mathf.Sqrt(2f * gravity * tuning.maxLaunchHeight);
            // A slide keeps its speed into a jump or a fall, so the air limit is the slide's.
            var slide = motor.sprintSpeed + motor.slideBoostCapMargin;
            return new MovementLimits(tuning, motor.sprintSpeed, motor.crouchSpeed, slide,
                Mathf.Max(jump, launch), Mathf.Abs(motor.terminalVelocity));
        }

        // Fastest planar speed, in m/s, the claimed state allows. Climb is scripted and slower than a sprint.
        // A state the server cannot name gets the most permissive limit.
        public float HorizontalSpeed(LocomotionStateId? state)
        {
            switch (state)
            {
                case LocomotionStateId.Grounded:
                case LocomotionStateId.Climb:
                    return _walkLimit;
                case LocomotionStateId.Crouch:
                    return _crouchLimit;
                case LocomotionStateId.Slide:
                case LocomotionStateId.Jump:
                case LocomotionStateId.Fall:
                    return _airLimit;
                default:
                    return Mathf.Max(_walkLimit, _airLimit);
            }
        }
    }
}

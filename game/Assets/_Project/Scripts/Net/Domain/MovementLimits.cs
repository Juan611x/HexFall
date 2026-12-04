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
        [Tooltip("Capacity, in metres, of the error budget: how much movement beyond the speed allowance a player may accumulate before a violation. The budget is spent by excess and refilled slowly (errorRecoveryPerSecond), not re-granted on every sample.")]
        public float positionSlack = 0.5f;
        [Tooltip("Metres per second the error budget refills while the player moves within the allowance.")]
        public float errorRecoveryPerSecond = 0.25f;
        [Tooltip("Longest interval, in seconds, a sample can be credited for. A longer silence (packet gap, standing still) earns no more than this. 3 s covers the stalls a WebSocket link shows (head-of-line blocking, retransmits); the owner's send time is not exposed to gameplay code, so the cap is the defence against banked distance.")]
        public float maxGapSeconds = 3f;
        [Tooltip("Interval, in seconds, assumed for a sample whose time is not after the last accepted one.")]
        public float minSampleSeconds = 0.02f;
        [Tooltip("Seconds a faster state's speed limit stays valid after the state is left (the body is still decelerating).")]
        public float stateGraceSeconds = 0.5f;
        [Tooltip("Highest launch apex, in metres, a rune circle may give. Sets the fastest legitimate ascent.")]
        public float maxLaunchHeight = 12f;
        [Tooltip("Furthest a declared teleport may move the player, in metres.")]
        public float teleportMaxRange = 60f;
        [Tooltip("Shortest time, in seconds, between two accepted teleports, judged on the server's arrival times. Each rune circle gates itself for 0.5 s but two circles may be used back to back and network jitter moves arrival times by tens of milliseconds, so this is well under the gate cooldown: it only stops teleport spam.")]
        public float teleportMinCooldown = 0.25f;
        [Tooltip("How close, in metres, the sampled position must be to the declared destination.")]
        public float teleportArrivalTolerance = 0.25f;
        [Tooltip("Seconds a teleport declaration waits for the matching position before it is dropped.")]
        public float teleportIntentLifetime = 1f;
        [Tooltip("Steepest ground the player may walk up, in metres of rise per metre of planar travel. Rise beyond it while claiming to be on the ground spends the error budget.")]
        public float groundedSlope = 1f;
        [Tooltip("Seconds a player may stay airborne without moving more than hoverBandMeters from where it last made progress (rising or falling) before it is flagged as hovering.")]
        public float hoverGraceSeconds = 1f;
        [Tooltip("Vertical distance, in metres, that counts as progress for the hover rule. Apexes of legitimate jumps stay inside it for well under the grace.")]
        public float hoverBandMeters = 0.5f;
        [Tooltip("How close, in metres, a sample must land to the correction target for the correction to count as obeyed.")]
        public float correctionLandTolerance = 0.5f;
        [Tooltip("Seconds to wait for a correction to land before sending it again (once, without a new strike) and, after another timeout, counting a new incident.")]
        public float correctionTimeoutSeconds = 1f;
        [Tooltip("Seconds a server placement (the spawn slot) waits for the owner to arrive before it is sent there. Longer than a correction: a client may still be loading when its player spawns.")]
        public float placementTimeoutSeconds = 5f;
        [Tooltip("While a server placement waits for a silent owner (still loading), how often, in seconds, the slot is sent again. A placement never counts a strike: a client that never arrives is the match lifecycle's to remove (T8).")]
        public float placementResendSeconds = 5f;
        [Tooltip("Seconds of airborne hover time the server forgives, per airborne spell, while no fresh state at all arrives from the owner (a link stall). It is what stops a WebSocket stall from reading as hovering; once spent, silence is judged like any other hover so withholding updates hides nothing for longer than this.")]
        public float hoverStallCreditSeconds = 5f;
        [Tooltip("Seconds without any update from the owner (state change or liveness beat) after which the link counts as stalled. A small multiple of the owner's beat interval (2.5 x 0.25 s), so the gaps between beats on a healthy link are not credited.")]
        public float linkStaleAfterSeconds = 0.6f;

        [Header("Teleports: registered rune circles only")]
        [Tooltip("How far outside a source circle's footprint, in metres, the last accepted position may be and still count as standing on it. Covers the sampling lag between the owner stepping on the circle and the server seeing it.")]
        public float teleportSourceTolerance = 1.5f;
        [Tooltip("How far, in metres, a declared destination may be from the circle's registered arrival point.")]
        public float teleportDestinationTolerance = 0.5f;
        [Tooltip("Share of a circle's own gate cooldown the server enforces between two uses of that circle by one player (below 1 to absorb network jitter).")]
        public float teleportCircleCooldownFactor = 0.8f;
        [Tooltip("Shortest time, in seconds, between two scans of the scene for rune circles that appeared since the last one. A scan only happens when a declaration matches no known link.")]
        public float teleportLinkRefreshSeconds = 1f;

        [Header("Ground and climb")]
        [Tooltip("How far, in metres, the server's ground probe may find the floor below a sampled position for a grounded claim to be confirmed.")]
        public float groundContactTolerance = 0.75f;
        [Tooltip("Radius, in metres, of the sphere the server's ground probe sweeps down.")]
        public float groundProbeRadius = 0.3f;
    }

    // The numbers the validator judges movement by, derived from the owner's motor tuning so they follow it
    // when it is retuned.
    public sealed class MovementLimits
    {
        private readonly float _walkLimit;
        private readonly float _crouchLimit;
        private readonly float _airLimit;

        private MovementLimits(MovementTuning tuning, float walk, float crouch, float air, float ascent, float descent, float airborneRise, float climbRise)
        {
            MaxAirborneRise = airborneRise;
            MaxClimbRise = climbRise;
            Tuning = tuning;
            _walkLimit = walk;
            _crouchLimit = crouch;
            _airLimit = air;
            MaxAscentSpeed = ascent;
            MaxDescentSpeed = descent;
        }

        public MovementTuning Tuning { get; }
        public float MaxAscentSpeed { get; }
        // Highest a body may be above where it last stood on the ground while airborne: the taller of a jump and
        // the highest rune-circle launch, plus the error budget's capacity.
        public float MaxAirborneRise { get; }
        // Highest a Climb claim may rise above where the body was when the climb began: the highest ledge the
        // climb system can grab (ClimbSettings.climbMaxHeight) plus the error budget's capacity. The server has no
        // ledge geometry, so a climb is bounded by what any climb can gain, not by the ledge in front of the body.
        public float MaxClimbRise { get; }
        public float MaxDescentSpeed { get; }
        public float TeleportMaxRange => Tuning.teleportMaxRange;
        public float TeleportMinCooldown => Tuning.teleportMinCooldown;
        public float TeleportIntentLifetime => Tuning.teleportIntentLifetime;

        // True for the states the body stands on something: the rise budget refills and the hover rule rests.
        public static bool IsGroundedClaim(LocomotionStateId? state) =>
            state == LocomotionStateId.Grounded || state == LocomotionStateId.Crouch ||
            state == LocomotionStateId.Slide || state == LocomotionStateId.Climb;

        public static MovementLimits From(LocomotionSettings motor, MovementTuning tuning)
        {
            var gravity = Mathf.Abs(motor.gravity);
            var jump = Mathf.Sqrt(2f * gravity * motor.jumpHeight);
            var launch = Mathf.Sqrt(2f * gravity * tuning.maxLaunchHeight);
            // A slide keeps its speed into a jump or a fall, so the air limit is the slide's.
            var slide = motor.sprintSpeed + motor.slideBoostCapMargin;
            return new MovementLimits(tuning, motor.sprintSpeed, motor.crouchSpeed, slide,
                Mathf.Max(jump, launch), Mathf.Abs(motor.terminalVelocity),
                Mathf.Max(motor.jumpHeight, tuning.maxLaunchHeight) + tuning.positionSlack,
                motor.climb.climbMaxHeight + tuning.positionSlack);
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

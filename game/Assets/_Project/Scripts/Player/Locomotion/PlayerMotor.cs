using System;
using HexFall.World.RuneCircles;
using UnityEngine;

namespace HexFall.Player.Locomotion
{
    // Feeds the locomotion machine with the intent and ground sensing each frame and applies the
    // resulting velocity and facing to the CharacterController.
    [RequireComponent(typeof(CharacterController), typeof(PlayerInputReader), typeof(PlayerLook))]
    public sealed class PlayerMotor : MonoBehaviour, IRuneCircleTarget
    {
        [SerializeField] private LocomotionSettings settings = new LocomotionSettings();
        [Header("Ground check")]
        [SerializeField] private float groundedOffset = -0.14f;
        [SerializeField] private float groundedRadius = 0.28f;
        [SerializeField] private LayerMask groundLayers = 1 | (1 << CollisionLayers.PlayerBlocker);
        [Header("Capsule")]
        [Tooltip("Height change per second when crouching or standing up.")]
        [SerializeField] private float capsuleResizeSpeed = 8f;

        private CharacterController _controller;
        private PlayerInputReader _input;
        private PlayerLook _look;
        private StandClearance _clearance;
        private LedgeProbe _ledgeProbe;
        private float _feetOffset;
        private float _height;
        private readonly RaycastHit[] _snapHits = new RaycastHit[8];

        // Raised after the body was placed discontinuously (rune circle, spawn placement) with its new pose,
        // so a network layer can teleport the synced transform instead of interpolating across the jump.
        public event Action<Vector3, Quaternion> Teleported;

        public LocomotionMachine Machine { get; private set; }
        public bool IsGrounded { get; private set; }
        public LayerMask GroundLayers => groundLayers;
        public float InputMagnitude { get; private set; }
        // The last ledge measured; only refreshed when a jump could start a climb. Used by the gizmos.
        public LedgeMeasurement LastLedge { get; private set; }

        public float CapsuleResizeSpeed => capsuleResizeSpeed;

        // The tuning this body moves by; a server reads it to derive the limits it validates movement against.
        public LocomotionSettings Settings => settings;

        public float GravityMagnitude => -settings.gravity;
        public float FacingYaw => transform.eulerAngles.y;

        // Bottom centre of the capsule, from the transform (the controller's bounds lag a teleport until
        // the next physics sync); the circles test this point against their footprint.
        public Vector3 FeetPosition => transform.position + Vector3.up * _feetOffset;

        // Throws the body upward (jump state, same animation and landing); ignored while climbing.
        public void Launch(float verticalSpeed) => Machine.Launch(verticalSpeed);

        // Places the body with its feet at position, facing yaw, keeping its planar momentum: the
        // controller is toggled so it accepts the new transform, the view turns by the same angle as the
        // body (no turn when the yaw is kept) and the follow camera is told the target jumped so it does
        // not lerp or clip through the level. Returns false, and does nothing, while climbing.
        public bool Teleport(Vector3 position, float yaw)
        {
            if (Machine.Current == LocomotionStateId.Climb) return false;
            return Place(position, yaw, force: false);
        }

        // The same placement for a move the server imposes (a movement correction): it does not wait for a
        // climb to end, the climb is left as by any other teleport.
        public bool ForceTeleport(Vector3 position, float yaw) => Place(position, yaw, force: true);

        private bool Place(Vector3 position, float yaw, bool force)
        {
            var origin = position - Vector3.up * _feetOffset;
            var turn = Mathf.DeltaAngle(transform.eulerAngles.y, yaw);
            var delta = origin - transform.position;
            _controller.enabled = false;
            transform.SetPositionAndRotation(origin, Quaternion.Euler(0f, yaw, 0f));
            _controller.enabled = true;

            IsGrounded = CheckGround();
            if (force) Machine.ForceTeleport(origin, yaw, IsGrounded);
            else Machine.Teleport(origin, yaw, IsGrounded);
            _look.AddYaw(turn);
            CameraWarp.Warp(_look.CameraTarget, delta);
            Teleported?.Invoke(transform.position, transform.rotation);
            return true;
        }

        // A copy that does not simulate (see NetworkPlayerControl) shows what the owner published: the
        // machine adopts it and the grounding the animator reads follows.
        public void Mirror(LocomotionSnapshot snapshot)
        {
            if (!Machine.Mirror(snapshot)) return;
            IsGrounded = snapshot.Grounded;
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _input = GetComponent<PlayerInputReader>();
            _look = GetComponent<PlayerLook>();
            Machine = new LocomotionMachine(settings, LocomotionStateId.Grounded);

            // Keep the capsule bottom where the prefab put it, whatever the height.
            _height = _controller.height;
            _feetOffset = _controller.center.y - _height * 0.5f;
            _clearance = new StandClearance(groundLayers, _controller.radius, settings.standHeight, _feetOffset, transform);
            // The climb keeps the body at the crouch height, so that is the capsule the landing must fit.
            _ledgeProbe = new LedgeProbe(groundLayers, _controller.radius, _controller.slopeLimit, settings.climb,
                settings.crouchHeight, transform);
        }

        private void Update()
        {
            var deltaTime = Time.deltaTime;
            IsGrounded = CheckGround();
            InputMagnitude = Mathf.Clamp01(_input.Move.magnitude);

            // Other systems (e.g. attack facing) may have turned the body since the last frame.
            Machine.Context.FacingYaw = transform.eulerAngles.y;

            // The climb path starts from, and is stepped relative to, where the body really is.
            Machine.Context.Position = transform.position;

            var canStand = _clearance.CanStand(transform.position, _height);
            var intent = new PlayerIntent(_input.Move, _input.Sprint, _input.ConsumeJumpPressed(), _look.Yaw,
                _input.ConsumeCrouchPressed());
            var ledge = SenseLedge(intent, deltaTime);
            Machine.Tick(intent, new GroundSense(IsGrounded, canStand, ledge), deltaTime);
            ApplyCapsule(deltaTime);

            if (Machine.Current == LocomotionStateId.Climb) FollowClimbPath();
            else
            {
                var wasGrounded = IsGrounded;
                _controller.Move(Machine.Context.Velocity * deltaTime);
                SnapToGround(wasGrounded);
            }
            transform.rotation = Quaternion.Euler(0f, Machine.Context.FacingYaw, 0f);
        }

        // Stairs and steep descents are steeper than the grounded stick speed follows, so the move leaves
        // the surface; probe down and pull the body back on (see GroundSnap for the rules). The tick then
        // counts as grounded, so the descent never turns into a Fall.
        private void SnapToGround(bool wasGroundedAtStart)
        {
            var ctx = Machine.Context;
            var grounded = _controller.isGrounded;
            // Only cast when the rules could allow a snap: skips the cast on flat ground and in the air.
            if (settings.groundSnapDistance <= 0f
                || !GroundSnap.IsCandidate(Machine.Current, wasGroundedAtStart, grounded, ctx.Velocity.y)) return;

            var drop = GroundSnap.Distance(Machine.Current, wasGroundedAtStart, grounded, ctx.Velocity.y,
                ProbeGroundBelow(settings.groundSnapDistance), settings.groundSnapDistance, _controller.slopeLimit);
            if (drop <= 0f) return;

            _controller.Move(Vector3.down * drop);
            Machine.MarkGrounded();
            IsGrounded = true;
        }

        // Casts the controller's lower sphere straight down, ignoring the body's own colliders; the distance
        // is the gap from the feet to the ground, the slope the angle of the surface found.
        private GroundSnapProbe ProbeGroundBelow(float maxDistance)
        {
            const float inset = 0.02f;
            var radius = _controller.radius;
            var center = transform.TransformPoint(_controller.center);
            var lower = center + Vector3.down * (_controller.height * 0.5f - radius);
            var count = Physics.SphereCastNonAlloc(lower, radius - inset, Vector3.down, _snapHits,
                maxDistance + inset + 0.05f, groundLayers, QueryTriggerInteraction.Ignore);

            var best = -1;
            for (var i = 0; i < count; i++)
            {
                if (_snapHits[i].collider.transform.IsChildOf(transform)) continue;
                if (_snapHits[i].distance <= 0f) continue; // started inside it: not ground below
                if (best < 0 || _snapHits[i].distance < _snapHits[best].distance) best = i;
            }
            if (best < 0) return GroundSnapProbe.None;

            var hit = _snapHits[best];
            // The sphere's contact normal on an edge (a stair nosing) leans; the face under the point is the walkable surface.
            var normal = hit.normal;
            if (Physics.Raycast(hit.point + Vector3.up * 0.1f, Vector3.down, out var face, 0.3f, groundLayers, QueryTriggerInteraction.Ignore)
                && !face.collider.transform.IsChildOf(transform))
                normal = face.normal;
            return new GroundSnapProbe(hit.distance + inset, Vector3.Angle(normal, Vector3.up));
        }

        // The ledge only matters when a jump press could start a climb (see ClimbEntry.ShouldProbe).
        // Skipping the casts otherwise keeps the probe off the hot path.
        private LedgeMeasurement SenseLedge(PlayerIntent intent, float deltaTime)
        {
            if (Machine.Current == LocomotionStateId.Climb) return default;
            if (!ClimbEntry.ShouldProbe(Machine.Context, intent, settings, deltaTime, IsGrounded)) return default;

            var wanted = Quaternion.Euler(0f, _look.Yaw, 0f) * new Vector3(intent.Move.x, 0f, intent.Move.y);
            LastLedge = _ledgeProbe.Measure(transform.position, wanted);
            return LastLedge;
        }

        // The climb is a scripted path through the edge, so the body is placed on it instead of moved
        // with the CharacterController, whose collision would snag or push the capsule on the corner it
        // is deliberately passing. The domain guarantees the space (headroom or landing) before it starts.
        // Toggling the controller makes it accept the new transform position.
        private void FollowClimbPath()
        {
            _controller.enabled = false;
            transform.position = Machine.Context.ClimbTarget;
            _controller.enabled = true;
        }

        private void OnDrawGizmosSelected()
        {
            var ledge = LastLedge;
            if (!ledge.HasLedge || settings == null || settings.climb == null) return;
            var kind = LedgeClassifier.Classify(ledge, settings.climb);
            Gizmos.color = kind == ClimbKind.ClimbUp ? Color.green : kind == ClimbKind.ClimbOver ? Color.cyan : Color.red;
            Gizmos.DrawSphere(ledge.TopPoint, 0.05f);
            var depth = float.IsInfinity(ledge.TopDepth) ? settings.climb.standDepth : ledge.TopDepth;
            Gizmos.DrawLine(ledge.TopPoint, ledge.TopPoint + ledge.ApproachDirection * depth);
            if (ledge.LandingClear)
            {
                var far = ledge.TopPoint + ledge.ApproachDirection * (ledge.TopDepth + settings.climb.landingClearDepth);
                Gizmos.DrawWireSphere(new Vector3(far.x, transform.position.y + ledge.LandingHeight, far.z), 0.1f);
            }
        }

        private void ApplyCapsule(float deltaTime)
        {
            var target = Machine.Context.BodyHeight;
            if (Mathf.Approximately(_height, target)) return;

            _height = CapsuleShape.Step(_height, target, capsuleResizeSpeed, deltaTime);
            var (height, centerY) = CapsuleShape.For(_height, _feetOffset);
            _controller.height = height;
            _controller.center = new Vector3(_controller.center.x, centerY, _controller.center.z);
        }

        private bool CheckGround()
        {
            var origin = new Vector3(transform.position.x, transform.position.y - groundedOffset, transform.position.z);
            return Physics.CheckSphere(origin, groundedRadius, groundLayers, QueryTriggerInteraction.Ignore);
        }
    }
}

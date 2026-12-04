using HexFall.Player.Locomotion;
using Unity.Netcode;
using UnityEngine;

namespace HexFall.Net
{
    // Carries the owner's locomotion to the other copies of a player. The owner publishes a snapshot of its
    // machine through an owner-written NetworkVariable; every other copy feeds it to its (non-simulating)
    // motor, so PlayerAnimatorBridge, the IK driver and the rest keep reading the machine and stay the only
    // writers of the animator. The copy also keeps a hurtbox with the mirrored capsule: its
    // CharacterController is off, and the controller is what projectiles and beams hit offline.
    [DisallowMultipleComponent]
    public sealed class NetworkLocomotionSync : NetworkBehaviour
    {
        private readonly NetworkVariable<NetLocomotion> _state = new NetworkVariable<NetLocomotion>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // Liveness of the owner's link: a counter the owner bumps a few times a second even when nothing else
        // changes. The server cannot tell "the owner stands still in the air" from "nothing arrived for a
        // while" by position alone (NetworkTransform sends only changes, and NGO does not expose the receive
        // time of a transform update to gameplay code), but a counter that keeps arriving proves the link is up.
        // NetworkMovementValidation reads UpdatesReceived to hold the hover clock through a stall.
        private readonly NetworkVariable<byte> _beat = new NetworkVariable<byte>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        [Tooltip("Seconds between the owner's liveness beats while nothing else changes. Low on purpose: 1 byte each.")]
        [SerializeField] private float beatIntervalSeconds = 0.25f;

        private float _nextBeat;

        // How many owner updates (a published state or a beat) this copy has received. Only meaningful on a copy
        // the owner does not own, i.e. on the server for a remote player.
        public int UpdatesReceived { get; private set; }

        private PlayerMotor _motor;
        private CharacterController _controller;
        private float _feetOffset;
        private float _targetHeight;
        private float _currentHeight;

        // The collider that stands in for the disabled controller on a remote copy; null on the owner.
        public CapsuleCollider Hurtbox { get; private set; }

        private bool _hurtboxActive = true;

        // A dead player is not a hit target: its hurtbox stays but collides with nothing until it respawns, and one
        // made while the player is dead starts off.
        public void SetHurtboxActive(bool active)
        {
            _hurtboxActive = active;
            if (Hurtbox != null) Hurtbox.enabled = active;
        }

        private bool _resolved;

        // Lazy so the component also works before Awake (EditMode prefab instances never get one).
        private void Resolve()
        {
            if (_resolved) return;
            _resolved = true;
            _motor = GetComponent<PlayerMotor>();
            _controller = GetComponent<CharacterController>();
            _feetOffset = _controller.center.y - _controller.height * 0.5f;
            _targetHeight = _currentHeight = _controller.height;
        }

        private void Awake() => Resolve();

        public override void OnNetworkSpawn()
        {
            _state.OnValueChanged += OnStateChanged;
            _beat.OnValueChanged += OnBeat;
            if (!IsOwner) Receive(_state.Value);
        }

        public override void OnNetworkDespawn()
        {
            _state.OnValueChanged -= OnStateChanged;
            _beat.OnValueChanged -= OnBeat;
        }

        private void OnStateChanged(NetLocomotion previous, NetLocomotion current)
        {
            if (IsOwner) return;
            UpdatesReceived++;
            Receive(current);
        }

        private void OnBeat(byte previous, byte current)
        {
            if (!IsOwner) UpdatesReceived++;
        }

        // The state the owner last published, for the server's movement check; false until the first publish
        // or when the byte is not a state this build knows.
        public bool TryGetPublishedState(out LocomotionStateId state)
        {
            var wire = _state.Value;
            state = (LocomotionStateId)wire.State;
            return wire.IsPublished && wire.HasKnownState;
        }

        // Applies a published snapshot to this copy.
        // Ignores a value the owner has not published yet (the variable's default) and one whose state is
        // unknown (owner-writable data is not trusted): the copy keeps what it shows.
        public void Receive(NetLocomotion wire)
        {
            Resolve();
            if (!wire.IsPublished || !wire.HasKnownState) return;
            var snapshot = wire.ToSnapshot();
            _targetHeight = snapshot.BodyHeight > 0f ? snapshot.BodyHeight : _targetHeight;
            if (_motor != null) _motor.Mirror(snapshot);
        }

        // Creates or removes the hurtbox: a remote copy has one, the owner (and an offline player) does not.
        public void SetMirroring(bool mirrors)
        {
            Resolve();
            if (!mirrors)
            {
                if (Hurtbox != null)
                {
                    if (Application.isPlaying) Destroy(Hurtbox);
                    else DestroyImmediate(Hurtbox);
                }
                Hurtbox = null;
                return;
            }
            if (Hurtbox != null) return;

            _currentHeight = _controller.height;
            Hurtbox = gameObject.AddComponent<CapsuleCollider>();
            Hurtbox.radius = _controller.radius;
            Hurtbox.direction = 1;
            Hurtbox.enabled = _hurtboxActive;
            Fit();
        }

        // Moves the hurtbox toward the mirrored height at the owner's resize speed, feet fixed.
        public void StepHurtbox(float deltaTime)
        {
            if (Hurtbox == null) return;
            var speed = _motor != null ? _motor.CapsuleResizeSpeed : 8f;
            _currentHeight = CapsuleShape.Step(_currentHeight, _targetHeight, speed, deltaTime);
            Fit();
        }

        private void Fit()
        {
            var (height, centerY) = CapsuleShape.For(_currentHeight, _feetOffset);
            Hurtbox.height = height;
            Hurtbox.center = new Vector3(_controller.center.x, centerY, _controller.center.z);
        }

        private void Update() => StepHurtbox(Time.deltaTime);

        // After the motor's Update, so the published snapshot is this frame's.
        private void LateUpdate()
        {
            Resolve();
            if (!IsSpawned || !IsOwner || _motor == null || _motor.Machine == null) return;
            var wire = NetLocomotion.From(LocomotionSnapshot.From(_motor.Machine, _motor.IsGrounded));
            if (!wire.Equals(_state.Value)) _state.Value = wire;

            if (Time.unscaledTime >= _nextBeat)
            {
                _nextBeat = Time.unscaledTime + Mathf.Max(0.05f, beatIntervalSeconds);
                _beat.Value = unchecked((byte)(_beat.Value + 1));
            }
        }
    }
}

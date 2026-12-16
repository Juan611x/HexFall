using System.Collections.Generic;
using HexFall.Player;
using HexFall.Player.Locomotion;
using Unity.Cinemachine;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HexFall.Net
{
    // Applies PlayerControlRules to the player prefab. Offline the player is untouched; when spawned, only the
    // owner reads input, runs the motor and takes the camera, and every other copy is moved by NetworkTransform.
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    public sealed class NetworkPlayerControl : NetworkBehaviour
    {
        [Header("Spawn ring (owner places its wizard here when it spawns)")]
        [SerializeField] private Vector3 spawnCentre = new Vector3(0f, 0.1f, 0f);
        [SerializeField] private float spawnRadius = 4f;
        [SerializeField] private int spawnSlots = 8;

        // Spawn slot, assigned by the server from the slots held by the players already spawned, so concurrent
        // players never share a slot even when their client ids collide modulo the slot count.
        private readonly NetworkVariable<int> _slot = new NetworkVariable<int>(NoSlot);

        // Bumped by the server every time it places the player on a slot again (a respawn). Declared after _slot on
        // purpose: both change in one update and are applied in declaration order, so the owner sees the new slot
        // by the time it sees a new count.
        private readonly NetworkVariable<byte> _placeCount = new NetworkVariable<byte>(0);

        private const int NoSlot = -1;
        private const int NotPlaced = -1;
        private bool _hadControl;
        private bool _alive = true;
        private bool _rising;
        private int _placedCount = NotPlaced;
        private bool _placing;

        // Runs before the reader's own OnEnable (execution order), so a copy that is not ours never locks the
        // cursor before spawn decides who owns it. With no network running the wizard never spawns and keeps
        // the offline behaviour (full control, cursor included).
        private void Awake()
        {
            var manager = NetworkManager.Singleton;
            var networkActive = manager != null && manager.IsListening;
            var reader = GetComponent<PlayerInputReader>();
            if (reader != null) reader.ControlsCursor = PlayerControlRules.ControlsCursorBeforeSpawn(networkActive);
        }

        // Applies a control decision to the player-side components.
        public void Apply(PlayerControl control)
        {
            // The cursor flag goes first: disabling the reader no longer touches the cursor once it is false,
            // so a player that loses control gives the cursor back explicitly.
            var reader = GetComponent<PlayerInputReader>();
            if (reader != null) reader.ControlsCursor = control.Looks;
            if (PlayerControlRules.ReleasesCursor(_hadControl, control))
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            _hadControl = control.Looks;

            // A look-only control (dead or rising owner) keeps the look chain alive: PlayerLook turns only the
            // camera target, never the body, and every other action is switched off below.
            SetEnabled<PlayerInput>(control.Looks);
            SetEnabled<PlayerInputReader>(control.Looks);
            SetEnabled<PlayerLook>(control.Looks);
            GateActions(control);
            SetEnabled<PlayerMotor>(control.SimulatesMotor);
            var controller = GetComponent<CharacterController>();
            if (controller != null) controller.enabled = control.SimulatesMotor;

            ApplyOwnerSystems(control.RunsOwnerSystems);
            var ik = GetComponent<PlayerIKDriver>();
            if (ik != null) ik.AimsWithLocalCamera = control.RunsOwnerSystems;
            var sync = GetComponent<NetworkLocomotionSync>();
            if (sync != null) sync.SetMirroring(control.MirrorsNetworkState);
        }

        // Enabling PlayerInput enables every action of its map, so the ones a look-only control must not
        // deliver (Move, Attack, Parry, Interact...) are switched off again, and back on when control returns.
        private void GateActions(PlayerControl control)
        {
            if (!Application.isPlaying || !control.Looks) return;
            var input = GetComponent<PlayerInput>();
            var map = input != null && input.enabled ? input.currentActionMap : null;
            if (map == null) return;
            foreach (var action in map.actions)
            {
                if (PlayerControlRules.AllowsAction(control, action.name)) action.Enable();
                else action.Disable();
            }
        }

        // Systems that act for the player in front of the screen. A remote copy keeps the animator bridge and
        // IK (they show the mirrored state) but not combat, spells, pickups, vitals or the HUD bindings (they
        // would read the local camera and bind the local HUD to another player; NetworkVitals feeds the owner's
    // PlayerVitals and the remote shield sphere instead). Locomotion sounds stay off
        // too: their sources are 2D, so a remote step would play at full volume whatever the distance.
        private void ApplyOwnerSystems(bool runs)
        {
            SetAllEnabled<PlayerCombat>(runs);
            SetAllEnabled<PlayerVitals>(runs);
            SetAllEnabled<SpellInteractor>(runs);
            SetAllEnabled<InteractPromptHud>(runs);
            SetAllEnabled<SpellRingHud>(runs);
            SetAllEnabled<PortraitColorHud>(runs);
            // The shield sphere runs on every spawned copy: remote copies draw it from the replicated guard
            // (NetworkVitals) and nothing in it reads input or the local camera.
            SetAllEnabled<MagicShield>(true);
            SetAllEnabled<WizardSfx>(runs);
            SetAllEnabled<ActionAnimatorBridge>(runs);
            SetAllEnabled<PlayerFootsteps>(runs);
            SetAllEnabled<PlayerLandings>(runs);
            SetAllEnabled<PlayerSlideScrape>(runs);
            // The hurt voice listens to the static local damage feed; a remote copy would grunt for the local player too.
            SetAllEnabled<PlayerHurtVoice>(runs);
        }

        private void SetAllEnabled<T>(bool enabled) where T : Behaviour
        {
            foreach (var component in GetComponentsInChildren<T>(true)) component.enabled = enabled;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _slot.Value = FirstFreeSlot();
                // The server places the player itself: its movement check starts at the slot and the owner's own
                // placement lands there with no declaration.
                var validation = GetComponent<NetworkMovementValidation>();
                if (validation != null) validation.PlaceAt(SlotPosition(_slot.Value));
            }
            _slot.OnValueChanged += OnSlotChanged;
            _placeCount.OnValueChanged += OnPlaceCountChanged;
            var motor = GetComponent<PlayerMotor>();
            if (motor != null) motor.Teleported += OnTeleported;
            ApplyCurrent();
        }

        // The seam between the Player assembly (which knows nothing of Netcode) and the synced transform: a
        // discontinuous move by the owner is announced as a teleport so remote copies do not interpolate.
        private void OnTeleported(Vector3 position, Quaternion rotation)
        {
            var syncedTransform = GetComponent<NetworkTransform>();
            var canCommit = syncedTransform != null && syncedTransform.CanCommitToTransform;
            if (!PlayerControlRules.SyncsTeleport(IsSpawned, IsOwner, canCommit)) return;
            // The server learns the move is intended before the transform that carries it arrives (same
            // reliable stream, in this order), so its movement check does not take the jump for a violation.
            // The slot placement is not announced: the server placed the player there itself.
            var validation = GetComponent<NetworkMovementValidation>();
            if (validation != null && !_placing) validation.AnnounceTeleport(position);
            syncedTransform.Teleport(position, rotation, transform.localScale);
        }

        private int FirstFreeSlot()
        {
            var held = new List<int>();
            foreach (var other in FindObjectsByType<NetworkPlayerControl>())
                if (other != this && other.IsSpawned && other._slot.Value != NoSlot) held.Add(other._slot.Value);
            return SpawnLayout.FirstFreeSlot(held, spawnSlots);
        }

        private void OnSlotChanged(int previous, int current) => PlaceOwner();

        private void OnPlaceCountChanged(byte previous, byte current) => PlaceOwner();

        // Runs after every behaviour (NetworkTransform included) has spawned, so the owner can place its wizard
        // and teleport the synced transform with it.
        protected override void OnNetworkPostSpawn() => PlaceOwner();

        // Places the owner on its slot once per placement the server made: at spawn, once the slot is known
        // (immediately on the host, after the first value sync on a client) and again for each respawn placement.
        private void PlaceOwner()
        {
            if (!IsOwner || _slot.Value == NoSlot || _placedCount == _placeCount.Value) return;
            _placedCount = _placeCount.Value;

            // OnTeleported replicates the move; it is not declared, the server already expects it (PlaceAt).
            var motor = GetComponent<PlayerMotor>();
            if (motor == null) return;
            _placing = true;
            try { motor.ForceTeleport(SlotPosition(_slot.Value), SpawnLayout.YawForSlot(_slot.Value, spawnSlots)); }
            finally { _placing = false; }
        }

        private Vector3 SlotPosition(int slot) => SpawnLayout.PositionForSlot(slot, spawnSlots, spawnRadius, spawnCentre);

        public int SlotCount => spawnSlots;

        public Vector3 PositionOfSlot(int slot) => SlotPosition(slot);

        // The slot the server last put this player on (-1 before the server assigned one).
        public int Slot => _slot.Value;

        // Server: puts the player on `slot` again (a respawn) through the same path as the first placement: the
        // slot is written, the movement check is moved with PlaceAt (a remote owner that does not arrive is
        // corrected there) and the new count tells the owner to place itself, with no teleport declaration.
        public void ServerPlaceAt(int slot)
        {
            if (!IsServer || !IsSpawned || slot < 0) return;
            _slot.Value = slot;
            var validation = GetComponent<NetworkMovementValidation>();
            if (validation != null) validation.PlaceAt(SlotPosition(slot));
            _placeCount.Value = (byte)(_placeCount.Value + 1);
        }

        public override void OnNetworkDespawn()
        {
            _slot.OnValueChanged -= OnSlotChanged;
            _placeCount.OnValueChanged -= OnPlaceCountChanged;
            var motor = GetComponent<PlayerMotor>();
            if (motor != null) motor.Teleported -= OnTeleported;
            _placedCount = NotPlaced;
            ReleaseCamera();
        }

        public override void OnGainedOwnership() => ApplyCurrent();

        public override void OnLostOwnership() => ApplyCurrent();

        // The server's word on whether this player is alive and rising from its respawn circle (both come from one
        // replicated value, NetworkVitals, so they change together). A dead or rising owner stops reading input and
        // moving but keeps its camera and HUD; control comes back once it is alive and no longer rising.
        public void SetLife(bool alive, bool rising)
        {
            if (_alive == alive && _rising == rising) return;
            _alive = alive;
            _rising = rising;
            if (IsSpawned) ApplyCurrent();
        }

        private void ApplyCurrent()
        {
            var control = PlayerControlRules.Resolve(IsSpawned, IsOwner, _alive, _rising);
            Apply(control);
            if (control.DrivesCamera) TakeCamera();
            else ReleaseCamera();
        }

        // The scene's follow camera now follows this player's camera target.
        private void TakeCamera()
        {
            var look = GetComponent<PlayerLook>();
            var camera = FindAnyObjectByType<CinemachineCamera>();
            if (look == null || camera == null) return;
            camera.Follow = look.CameraTarget;
        }

        private void ReleaseCamera()
        {
            var look = GetComponent<PlayerLook>();
            var camera = FindAnyObjectByType<CinemachineCamera>();
            if (look != null && camera != null && camera.Follow == look.CameraTarget) camera.Follow = null;
        }

        private void SetEnabled<T>(bool enabled) where T : Behaviour
        {
            var component = GetComponent<T>();
            if (component != null) component.enabled = enabled;
        }
    }
}

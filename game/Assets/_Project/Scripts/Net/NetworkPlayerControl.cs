using System.Collections.Generic;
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

        private const int NoSlot = -1;
        private bool _hadControl;
        private bool _placed;

        // Runs before the reader's own OnEnable (execution order), so a copy that is not ours never locks the
        // cursor before spawn decides who owns it.
        private void Awake()
        {
            var reader = GetComponent<PlayerInputReader>();
            if (reader != null) reader.ControlsCursor = false;
        }

        // Applies a control decision to the player-side components.
        public void Apply(PlayerControl control)
        {
            // The cursor flag goes first: disabling the reader no longer touches the cursor once it is false,
            // so a player that loses control gives the cursor back explicitly.
            var reader = GetComponent<PlayerInputReader>();
            if (reader != null) reader.ControlsCursor = control.ReadsInput;
            if (PlayerControlRules.ReleasesCursor(_hadControl, control))
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            _hadControl = control.ReadsInput;

            SetEnabled<PlayerInput>(control.ReadsInput);
            SetEnabled<PlayerInputReader>(control.ReadsInput);
            SetEnabled<PlayerLook>(control.ReadsInput);
            SetEnabled<PlayerMotor>(control.SimulatesMotor);
            var controller = GetComponent<CharacterController>();
            if (controller != null) controller.enabled = control.SimulatesMotor;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) _slot.Value = FirstFreeSlot();
            _slot.OnValueChanged += OnSlotChanged;
            ApplyCurrent();
        }

        private int FirstFreeSlot()
        {
            var held = new List<int>();
            foreach (var other in FindObjectsByType<NetworkPlayerControl>())
                if (other != this && other.IsSpawned && other._slot.Value != NoSlot) held.Add(other._slot.Value);
            return SpawnLayout.FirstFreeSlot(held, spawnSlots);
        }

        private void OnSlotChanged(int previous, int current) => PlaceOwner();

        // Runs after every behaviour (NetworkTransform included) has spawned, so the owner can place its wizard
        // and teleport the synced transform with it.
        protected override void OnNetworkPostSpawn() => PlaceOwner();

        // Places the owner once the server-assigned slot is known (immediately on the host, after the first
        // value sync on a client).
        private void PlaceOwner()
        {
            if (!IsOwner || _placed || _slot.Value == NoSlot) return;
            _placed = true;

            var motor = GetComponent<PlayerMotor>();
            if (motor != null)
            {
                motor.Teleport(SpawnLayout.PositionForSlot(_slot.Value, spawnSlots, spawnRadius, spawnCentre),
                    SpawnLayout.YawForSlot(_slot.Value, spawnSlots));
            }

            var syncedTransform = GetComponent<NetworkTransform>();
            if (syncedTransform != null && syncedTransform.CanCommitToTransform)
                syncedTransform.Teleport(transform.position, transform.rotation, transform.localScale);
        }

        public override void OnNetworkDespawn()
        {
            _slot.OnValueChanged -= OnSlotChanged;
            _placed = false;
            ReleaseCamera();
        }

        public override void OnGainedOwnership() => ApplyCurrent();

        public override void OnLostOwnership() => ApplyCurrent();

        private void ApplyCurrent()
        {
            var control = PlayerControlRules.Resolve(IsSpawned, IsOwner);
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

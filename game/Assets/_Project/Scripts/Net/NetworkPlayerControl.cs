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
    public sealed class NetworkPlayerControl : NetworkBehaviour
    {
        [Header("Spawn ring (owner places its wizard here when it spawns)")]
        [SerializeField] private Vector3 spawnCentre = new Vector3(0f, 0.1f, 0f);
        [SerializeField] private float spawnRadius = 4f;
        [SerializeField] private int spawnSlots = 8;

        // Applies a control decision to the player-side components.
        public void Apply(PlayerControl control)
        {
            // The cursor flag goes first: disabling the reader releases the cursor, enabling it locks it.
            var reader = GetComponent<PlayerInputReader>();
            if (reader != null) reader.ControlsCursor = control.ReadsInput;

            SetEnabled<PlayerInput>(control.ReadsInput);
            SetEnabled<PlayerInputReader>(control.ReadsInput);
            SetEnabled<PlayerLook>(control.ReadsInput);
            SetEnabled<PlayerMotor>(control.SimulatesMotor);
            var controller = GetComponent<CharacterController>();
            if (controller != null) controller.enabled = control.SimulatesMotor;
        }

        public override void OnNetworkSpawn()
        {
            ApplyCurrent();
        }

        // Runs after every behaviour (NetworkTransform included) has spawned, so the owner can place its wizard
        // and teleport the synced transform with it.
        protected override void OnNetworkPostSpawn()
        {
            if (!IsOwner) return;

            var motor = GetComponent<PlayerMotor>();
            if (motor != null)
            {
                var clientId = OwnerClientId;
                motor.Teleport(SpawnLayout.PositionFor(clientId, spawnSlots, spawnRadius, spawnCentre),
                    SpawnLayout.YawFor(clientId, spawnSlots));
            }

            var syncedTransform = GetComponent<NetworkTransform>();
            if (syncedTransform != null && syncedTransform.CanCommitToTransform)
                syncedTransform.Teleport(transform.position, transform.rotation, transform.localScale);
        }

        public override void OnNetworkDespawn()
        {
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

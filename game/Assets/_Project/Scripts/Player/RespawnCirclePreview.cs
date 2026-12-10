using HexFall.World.RuneCircles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HexFall.Player
{
    // Sandbox helper: pressing the spawn key opens a respawn circle on the ground in front of the anchor (the
    // player) and lets it close by itself after a short hold, so the effect can be tuned without a match.
    public sealed class RespawnCirclePreview : MonoBehaviour
    {
        public const string DefaultBinding = "<Keyboard>/g";

        [SerializeField] private RespawnCircleVfx prefab;
        [SerializeField] private Transform anchor;
        [Tooltip("Metres in front of the anchor, on its horizontal facing.")]
        [SerializeField] private float distance = 3f;
        [Tooltip("Seconds the circle stays open before it closes by itself.")]
        [SerializeField] private float holdSeconds = 2f;
        [Tooltip("Layers the circle snaps to; everything except Ignore Raycast and the player by default.")]
        [SerializeField] private LayerMask groundLayers = ~((1 << 2) | (1 << 8));
        [SerializeField] private InputAction spawn = new InputAction("SpawnRespawnCircle", InputActionType.Button, DefaultBinding);

        public RespawnCircleVfx Prefab => prefab;
        public Transform Anchor => anchor;
        public LayerMask GroundLayers => groundLayers;

        internal void Configure(RespawnCircleVfx newPrefab, Transform newAnchor, float newDistance, float newHoldSeconds, LayerMask? newGroundLayers = null)
        {
            prefab = newPrefab;
            anchor = newAnchor;
            distance = newDistance;
            holdSeconds = newHoldSeconds;
            if (newGroundLayers.HasValue) groundLayers = newGroundLayers.Value;
        }

        private void OnEnable()
        {
            spawn.performed += OnSpawn;
            spawn.Enable();
        }

        private void OnDisable()
        {
            spawn.performed -= OnSpawn;
            spawn.Disable();
        }

        private void OnSpawn(InputAction.CallbackContext _) => Spawn();

        // Places a circle in the world, opens it and returns it; null when the preview is not wired.
        public RespawnCircleVfx Spawn()
        {
            if (prefab == null) return null;
            var origin = anchor != null ? anchor : transform;
            var facing = Vector3.ProjectOnPlane(origin.forward, Vector3.up);
            if (facing.sqrMagnitude < 1e-4f) facing = Vector3.forward;
            var point = origin.position + facing.normalized * distance;
            if (Physics.Raycast(point + Vector3.up * 2f, Vector3.down, out var hit, 10f, groundLayers, QueryTriggerInteraction.Ignore))
                point.y = hit.point.y;
            else
                point.y = origin.position.y;

            var circle = Instantiate(prefab, point, Quaternion.identity);
            circle.SetAutoCloseAfter(holdSeconds);
            circle.Open();
            return circle;
        }
    }
}

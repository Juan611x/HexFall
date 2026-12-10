using HexFall.World.RuneCircles;
using Unity.Netcode;
using UnityEngine;

namespace HexFall.Net
{
    // Puts the white respawn circle under a rising player on EVERY copy (owner, host, remote), driven by the
    // replicated rising flag (NetworkVitals.RisingChanged): the circle opens when the rise begins and closes when
    // the server ends it (window over, or the player died or left meanwhile).
    //  - Where: the spawn slot's position (NetworkPlayerControl.Slot, replicated), snapped down to the ground. Not
    //    the player's transform: a remote copy's transform is still interpolating from where the player died when
    //    the flag arrives, whereas the slot is the same everywhere. The spawn waits one frame so the slot of the
    //    revive has arrived too (slot and vitals are separate replicated values).
    //  - Never follows the player: the circle is instantiated with no parent at a world position.
    //  - Late joiner: no event reaches a copy that spawns while its player already rises, so the spawner reads
    //    Rising once at spawn and opens the circle then; it closes with the rest of the rise.
    // The decisions are RespawnCircleCues'; this is the thin wiring.
    [DisallowMultipleComponent]
    public sealed class RespawnCircleSpawner : NetworkBehaviour
    {
        // Everything except Ignore Raycast and the player's own layer.
        public static readonly LayerMask DefaultGroundLayers = ~((1 << 2) | (1 << 8));

        [SerializeField] private RespawnCircleVfx circlePrefab;
        [Tooltip("Layers the circle snaps down to.")]
        [SerializeField] private LayerMask groundLayers = DefaultGroundLayers;

        private readonly RespawnCircleCues _cues = new RespawnCircleCues();
        private NetworkVitals _vitals;
        private NetworkPlayerControl _control;
        private RespawnCircleVfx _circle;

        // Snaps a point down to the ground below it (triggers ignored); the point itself when there is none.
        internal static Vector3 Ground(Vector3 spot, LayerMask layers)
        {
            if (Physics.Raycast(spot + Vector3.up * 2f, Vector3.down, out var hit, 10f, layers, QueryTriggerInteraction.Ignore))
                spot.y = hit.point.y;
            return spot;
        }

        // Instantiates a circle in the world (no parent) and opens it; null without a prefab.
        internal static RespawnCircleVfx Place(RespawnCircleVfx prefab, Vector3 spot)
        {
            if (prefab == null) return null;
            var circle = Instantiate(prefab, spot, Quaternion.identity);
            circle.Open();
            return circle;
        }

        private void Awake()
        {
            _vitals = GetComponent<NetworkVitals>();
            _control = GetComponent<NetworkPlayerControl>();
        }

        public override void OnNetworkSpawn()
        {
            if (_vitals == null) return;
            _vitals.RisingChanged += OnRisingChanged;
            if (_vitals.Rising) Apply(_cues.SetRising(true));
        }

        public override void OnNetworkDespawn()
        {
            if (_vitals != null) _vitals.RisingChanged -= OnRisingChanged;
            Apply(_cues.Release());
        }

        private void OnRisingChanged(bool rising) => Apply(_cues.SetRising(rising));

        private void Update() => Apply(_cues.Frame());

        private void Apply(RespawnCircleCue cue)
        {
            if (cue == RespawnCircleCue.Spawn) _circle = Place(circlePrefab, Ground(SpawnSpot(), groundLayers));
            else if (cue == RespawnCircleCue.Close && _circle != null)
            {
                _circle.Close();
                _circle = null;
            }
        }

        // The spawn slot's position; the player's own position before the server has assigned a slot.
        private Vector3 SpawnSpot() =>
            _control != null && _control.Slot >= 0 ? _control.PositionOfSlot(_control.Slot) : transform.position;
    }
}

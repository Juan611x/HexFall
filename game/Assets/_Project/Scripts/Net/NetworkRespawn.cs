using System.Collections.Generic;
using HexFall.Player.Server;
using Unity.Netcode;
using UnityEngine;

namespace HexFall.Net
{
    // Brings a dead player back (server only; every other machine just sees the replicated result).
    //  - Watch: each network tick the server looks at its combatant. A player that is dead gets a RespawnSchedule
    //    (DelaySeconds after the death was seen); when it is due the player respawns. It watches health, not the
    //    score, so a death from any cause comes back.
    //  - Where: the spawn ring of NetworkPlayerControl. SpawnChooser takes the slot farthest from every living
    //    player (ground plane), so nobody comes back on top of a fight; with nobody else alive it walks the ring.
    //    The placement is the first spawn's own path: ServerPlaceAt writes the slot, moves the movement check
    //    (PlaceAt, which corrects a remote owner that does not arrive) and tells the owner to place itself.
    //  - What: ServerCombatant.Respawn (full health and shield, the base spell, no cooldown, charge state gone),
    //    then the vitals and the held spell are published at once. The alive flag in NetworkVitals gives the owner
    //    its control back and shows the body again on every copy.
    // A player that leaves while dead takes its component with it: the tick stops and nothing is left to run.
    [DisallowMultipleComponent]
    public sealed class NetworkRespawn : NetworkBehaviour
    {
        [Tooltip("Seconds between the server noticing a death and the respawn.")]
        [SerializeField] private float delaySeconds = 3f;

        private readonly RespawnSchedule _schedule = new RespawnSchedule();
        private NetworkCombat _combat;
        private NetworkPlayerControl _control;
        private NetworkLoadout _loadout;
        private NetworkScore _score;

        public float DelaySeconds
        {
            get => delaySeconds;
            set => delaySeconds = value;
        }

        // Respawns this player has had since it spawned (server).
        public int Respawns { get; private set; }

        // Server: dead and waiting for the delay to pass.
        public bool IsWaiting => _schedule.IsPending;

        public override void OnNetworkSpawn()
        {
            _combat = GetComponent<NetworkCombat>();
            _control = GetComponent<NetworkPlayerControl>();
            _loadout = GetComponent<NetworkLoadout>();
            _score = GetComponent<NetworkScore>();
            if (IsServer) NetworkManager.NetworkTickSystem.Tick += OnTick;
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager != null && NetworkManager.NetworkTickSystem != null) NetworkManager.NetworkTickSystem.Tick -= OnTick;
            _schedule.Clear();
        }

        private void OnTick()
        {
            var combatant = _combat != null ? _combat.Combatant : null;
            if (combatant == null) return;
            if (combatant.IsAlive)
            {
                _schedule.Clear();
                return;
            }
            var now = _combat.ServerNow;
            _schedule.Start(now, delaySeconds);
            if (_schedule.IsDue(now)) Respawn(now);
        }

        // Server: the player comes back now.
        public void Respawn(float now)
        {
            if (Revive(now, _control != null ? ChooseSlot() : -1)) Respawns++;
        }

        // Server: a match begins and the player starts it afresh on `slot` (any number; it wraps round the ring) with
        // full vitals, dead or alive. It is not a respawn, so the respawn count is untouched.
        public void ServerRestart(float now, int slot) =>
            Revive(now, _control != null && _control.SlotCount > 0 ? Mathf.Abs(slot) % _control.SlotCount : -1);

        private bool Revive(float now, int slot)
        {
            var combatant = _combat.Combatant;
            if (combatant == null) return false;
            _schedule.Clear();
            if (_control != null && slot >= 0) _control.ServerPlaceAt(slot);
            combatant.Respawn(now);
            if (_score != null) _score.ServerRespawned();
            if (_loadout != null) _loadout.RefreshHeld();
            if (_combat.Vitals != null) _combat.Vitals.Refresh();
            return true;
        }

        private int ChooseSlot()
        {
            var slots = new List<Vector3>(_control.SlotCount);
            for (var slot = 0; slot < _control.SlotCount; slot++) slots.Add(_control.PositionOfSlot(slot));
            var living = new List<Vector3>();
            foreach (var other in FindObjectsByType<NetworkCombat>())
                if (other != _combat && other.IsSpawned && other.Combatant != null && other.Combatant.IsAlive)
                    living.Add(other.transform.position);
            return SpawnChooser.Choose(slots, living, _control.Slot);
        }
    }
}

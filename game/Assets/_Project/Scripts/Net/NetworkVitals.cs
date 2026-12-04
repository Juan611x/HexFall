using System;
using HexFall.Player;
using HexFall.Player.Server;
using Unity.Netcode;
using UnityEngine;

namespace HexFall.Net
{
    // The replicated health and shield of one networked wizard (DD-024, DD-025).
    //  - Server: reads the ServerCombatant that NetworkCombat owns every network tick (shield charges recharge with
    //    time) and after every resolved hit, and writes a 7 byte NetVitals when it changed. Nothing else writes it.
    //  - Everyone: reads it. PlayerVitals is switched to a view on every spawned copy, so no client ever applies
    //    damage locally; the owner's view drives the HUD. A dead owner loses control (NetworkPlayerControl).
    //  - Feedback: HitShown tells every client what a hit did to this player (damage and shield grade): a parried
    //    hit pulses the shield. Remote copies draw their shield sphere from the replicated guard flag.
    // Eliminations, score and respawn belong to the match (U4): the server only sets health to 0, which is "dead".
    [DisallowMultipleComponent]
    public sealed class NetworkVitals : NetworkBehaviour
    {
        private readonly NetworkVariable<NetVitals> _vitals = new NetworkVariable<NetVitals>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private NetworkCombat _combat;
        private PlayerVitals _view;
        private NetworkPlayerControl _control;
        private MagicShield _shield;
        private bool _alive = true;
        private bool _guarding;

        // The vitals as last replicated. Before the server's first write it is the empty default (not alive).
        public VitalsState State => _vitals.Value.ToState();

        public bool Published => _vitals.Value.Published;

        // A hit on this player was confirmed by the server: the shield's grade and the damage it took.
        public event Action<ParryGrade, int> HitShown;

        private void Awake()
        {
            _combat = GetComponent<NetworkCombat>();
            _view = GetComponent<PlayerVitals>();
            _control = GetComponent<NetworkPlayerControl>();
            _shield = GetComponentInChildren<MagicShield>(true);
        }

        public override void OnNetworkSpawn()
        {
            if (_view != null) _view.UseReplicatedState(true);
            _vitals.OnValueChanged += OnChanged;
            if (IsServer)
            {
                NetworkManager.NetworkTickSystem.Tick += Refresh;
                Refresh();
            }
            Present(_vitals.Value);
        }

        public override void OnNetworkDespawn()
        {
            _vitals.OnValueChanged -= OnChanged;
            if (NetworkManager != null && NetworkManager.NetworkTickSystem != null) NetworkManager.NetworkTickSystem.Tick -= Refresh;
            if (_view != null) _view.UseReplicatedState(false);
            _alive = true;
            _guarding = false;
            if (_control != null) _control.SetAlive(true);
        }

        // Server: writes the combatant's current vitals when they differ from what is replicated.
        public void Refresh()
        {
            if (!IsServer || !IsSpawned || _combat == null || _combat.Combatant == null) return;
            var next = NetVitals.From(VitalsState.From(_combat.Combatant, _combat.ServerNow));
            if (next.Equals(_vitals.Value)) return;
            _vitals.Value = next;
            Present(next);
        }

        private void OnChanged(NetVitals previous, NetVitals current) => Present(current);

        // Shows one replicated value: the owner's HUD, the alive state of the control and a remote guard.
        private void Present(NetVitals value)
        {
            if (!value.Published) return;
            var state = value.ToState();
            if (IsOwner && _view != null) _view.ApplyReplicated(state.Health, state.MaxHealth, state.ShieldCharges, state.MaxShieldCharges);
            if (state.Alive != _alive)
            {
                _alive = state.Alive;
                if (_control != null) _control.SetAlive(_alive);
            }
            if (state.Guarding && !_guarding && IsClient && !IsOwner && _shield != null && _combat != null)
                _shield.Flash(_combat.GuardSeconds);
            _guarding = state.Guarding;
        }

        // Called on every client when the server confirmed a hit on this player.
        public void ShowHit(ParryGrade grade, int damage)
        {
            if (grade != ParryGrade.None && _shield != null) _shield.Deflect();
            HitShown?.Invoke(grade, damage);
        }
    }
}

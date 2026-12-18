using System;
using HexFall.Player;
using HexFall.Player.Locomotion;
using HexFall.Player.Server;
using HexFall.Player.Spells;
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
    // Eliminations and score are NetworkScore's, the respawn NetworkRespawn's: here health 0 is "dead". A dead player's body
    // keeps its place and plays the death animation on every copy while its hurtbox is switched off (SetHittable);
    // the hurtbox comes back with the respawn.
    [DisallowMultipleComponent]
    public sealed class NetworkVitals : NetworkBehaviour
    {
        private readonly NetworkVariable<NetVitals> _vitals = new NetworkVariable<NetVitals>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private NetworkCombat _combat;
        private PlayerVitals _view;
        private NetworkPlayerControl _control;
        private PlayerAnimatorBridge _animatorBridge;
        private ActionAnimatorBridge _actionBridge;
        private MagicShield _shield;
        private HitFeedback _feedback;
        private bool _alive = true;
        private bool _rising;
        private bool _guarding;

        // The vitals as last replicated. Before the server's first write it is the empty default (not alive).
        public VitalsState State => _vitals.Value.ToState();

        public bool Published => _vitals.Value.Published;

        // True on every copy while the server has this player rising from its respawn circle (as last presented).
        public bool Rising => _rising;

        // The rising state changed on this copy: true when the rise begins (revive), false when the server ends it
        // (window over, or the player died during it). Raised after control and the body were updated.
        public event Action<bool> RisingChanged;

        // A hit on this player was confirmed by the server: the shield's grade and the damage it took.
        public event Action<ParryGrade, int> HitShown;

        private void Awake()
        {
            _combat = GetComponent<NetworkCombat>();
            _view = GetComponent<PlayerVitals>();
            _control = GetComponent<NetworkPlayerControl>();
            _animatorBridge = GetComponent<PlayerAnimatorBridge>();
            _actionBridge = GetComponent<ActionAnimatorBridge>();
            _shield = GetComponentInChildren<MagicShield>(true);
            _feedback = GetComponent<HitFeedback>();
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
            var wasRising = _rising;
            _rising = false;
            if (_control != null) _control.SetLife(true, false);
            if (_animatorBridge != null) _animatorBridge.SetRising(false);
            if (_animatorBridge != null) _animatorBridge.SetDead(false);
            if (_actionBridge != null) _actionBridge.SetDead(false);
            SetHittable(true);
            if (wasRising) RisingChanged?.Invoke(false);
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
            // Alive and rising arrive in one value, so control is resolved from both at once: the owner never
            // has a frame that is alive but not yet rising.
            var aliveChanged = state.Alive != _alive;
            var risingChanged = state.Rising != _rising;
            _alive = state.Alive;
            _rising = state.Rising;
            if (aliveChanged || risingChanged)
            {
                if (_control != null) _control.SetLife(_alive, _rising);
                if (aliveChanged)
                {
                    SetHittable(_alive);
                    if (_actionBridge != null) _actionBridge.SetDead(!_alive);
                }
                if (_animatorBridge != null)
                {
                    // Every copy shows the death and the rise, remote ones included (their bridge keeps running on
                    // mirrored state). Dying goes first so a rise cut short by death cannot stand the body up; a
                    // revive starts the rise first so leaving death hands over to it.
                    if (aliveChanged && !_alive) _animatorBridge.SetDead(true);
                    if (risingChanged) _animatorBridge.SetRising(_rising);
                    if (aliveChanged && _alive) _animatorBridge.SetDead(false);
                }
                if (risingChanged) RisingChanged?.Invoke(_rising);
            }
            if (state.Guarding && !_guarding && IsClient && !IsOwner && _shield != null && _combat != null)
                _shield.Flash(_combat.GuardSeconds);
            _guarding = state.Guarding;
        }

        // A dead player's body stays on screen, lying in its death pose until the respawn, but is not a hit target on any
        // copy; the respawn gives the hurtbox back. The shield sphere, beam and charge orb are effects of their own and
        // keep their state.
        private void SetHittable(bool hittable)
        {
            var sync = GetComponent<NetworkLocomotionSync>();
            if (sync != null) sync.SetHurtboxActive(hittable);
        }

        // Called on every client when the server confirmed a hit on this player.
        public void ShowHit(ParryGrade grade, int damage, HitInfo hit)
        {
            if (grade != ParryGrade.None && _shield != null) _shield.Deflect();
            if (_feedback != null)
            {
                _feedback.Show(hit, damage);
                if (grade != ParryGrade.None) _feedback.ShowShield(hit);
            }
            // Only the human playing this wizard feels the hit. IsOwner is also true on the host for any server-owned
            // object (a bot), so it must be the local player object.
            if (IsLocalPlayer) LocalDamageFeed.Report(new LocalDamage(damage, grade, LocalDamage.OriginOf(hit), State.MaxHealth));
            HitShown?.Invoke(grade, damage);
        }
    }
}

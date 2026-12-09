using System;
using HexFall.Player;
using HexFall.Player.Server;
using Unity.Netcode;
using UnityEngine;

namespace HexFall.Net
{
    // What a networked wizard holds and how it picks things up (DD-024: the server decides).
    //  - Owner -> server: PickupRpc(id), 1 byte, "I want pickup `id`" (an Interact on a spell pickup, or a touch on
    //    an auto-collected one that the NetworkPickups hub forwards). The RPC is Owner-only.
    //  - Server: NetworkPickups judges it (alive, in reach, available, would change something) and applies it to
    //    the ServerCombatant: a spell is held (the running cooldown carries over), health and shield are restored.
    //    A refusal goes back to the owner as PickupRefusedRpc (id, result), 2 bytes; nothing else changes.
    //  - Server: writes the held spell id (2 bytes) whenever the combatant's changes, so a respawn that resets it
    //    reaches everyone too. Nothing else writes it.
    //  - Everyone: the held spell is applied to this copy's PlayerCombat (the owner's cast, HUD ring and staff
    //    follow it). SpellInteractor never swaps locally on an owner: it asks through this (ISpellInteractRelay).
    // The owner predicts nothing: the pickup, the spell and the health change when the server's word arrives.
    [DisallowMultipleComponent]
    public sealed class NetworkLoadout : NetworkBehaviour, ISpellInteractRelay
    {
        private readonly NetworkVariable<ushort> _held = new NetworkVariable<ushort>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private NetworkCombat _combat;
        private PlayerCombat _player;
        private SpellInteractor _interactor;

        public NetworkCombat Combat => _combat != null ? _combat : (_combat = GetComponent<NetworkCombat>());

        // The spell the server says this wizard holds (None before the server's first write).
        public SpellId Held => new SpellId(_held.Value);

        // Owner: the server refused a request (the pickup id and why).
        public event Action<byte, PickupResult> PickupRefused;

        // Everyone: the held spell changed.
        public event Action<SpellId> HeldChanged;

        // ISpellInteractRelay: only a spawned owner asks the server; every other copy leaves the interactor alone.
        public bool Relaying => IsSpawned && IsOwner;

        public override void OnNetworkSpawn()
        {
            _player = GetComponent<PlayerCombat>();
            _interactor = GetComponent<SpellInteractor>();
            _held.OnValueChanged += OnHeldChanged;
            RefreshRelay();
            if (IsServer)
            {
                NetworkManager.NetworkTickSystem.Tick += RefreshHeld;
                RefreshHeld();
            }
            ApplyHeld(_held.Value);
        }

        public override void OnNetworkDespawn()
        {
            _held.OnValueChanged -= OnHeldChanged;
            if (NetworkManager != null && NetworkManager.NetworkTickSystem != null) NetworkManager.NetworkTickSystem.Tick -= RefreshHeld;
            if (_interactor != null && ReferenceEquals(_interactor.Relay, this)) _interactor.Relay = null;
        }

        public override void OnGainedOwnership() => RefreshRelay();

        public override void OnLostOwnership() => RefreshRelay();

        private void RefreshRelay()
        {
            if (_interactor == null) return;
            if (Relaying) _interactor.Relay = this;
            else if (ReferenceEquals(_interactor.Relay, this)) _interactor.Relay = null;
        }

        // ---- Owner ----

        // ISpellInteractRelay: Interact with this spell pickup as the target.
        public void InteractWith(SpellPickup pickup)
        {
            var hub = NetworkPickups.Current;
            var id = hub != null ? hub.IdOf(pickup) : -1;
            if (id >= 0) RequestPickup((byte)id);
        }

        // Asks the server for pickup `id`. A no-op anywhere but on a spawned owner.
        public void RequestPickup(byte id)
        {
            if (!IsSpawned || !IsOwner) return;
            PickupRpc(id);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PickupRpc(byte id) => ReceiveCollect(id);

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void PickupRefusedRpc(byte id, byte result) => PickupRefused?.Invoke(id, (PickupResult)result);

        // ---- Server ----

        // Server: judges one request to take a pickup. Public so the host test can drive the server path without a
        // second process; the RPC calls it with exactly the id that came over the wire.
        public PickupResult ReceiveCollect(byte id)
        {
            if (!IsServer) return PickupResult.UnknownPickup;
            if (!NetworkMatchState.PlayAllowed)
            {
                // The match waits for players: nothing can be taken yet, and the owner is told like for any refusal.
                PickupRefusedRpc(id, (byte)PickupResult.MatchNotRunning);
                return PickupResult.MatchNotRunning;
            }
            var hub = NetworkPickups.Current;
            if (hub == null)
            {
                // No level hub is spawned: nothing can be taken, and the owner is told like for any other refusal.
                PickupRefusedRpc(id, (byte)PickupResult.UnknownPickup);
                return PickupResult.UnknownPickup;
            }
            var result = hub.Collect(id, this);
            if (result != PickupResult.Collected)
            {
                PickupRefusedRpc(id, (byte)result);
                return result;
            }
            RefreshHeld(); // the new spell reaches everyone now, not on the next tick
            if (Combat != null && Combat.Vitals != null) Combat.Vitals.Refresh();
            return result;
        }

        // Server: writes the combatant's held spell when it differs from what is replicated.
        public void RefreshHeld()
        {
            if (!IsServer || !IsSpawned || Combat == null || Combat.Combatant == null) return;
            var id = Combat.Combatant.HeldSpell.Value;
            if (id == _held.Value) return;
            _held.Value = id;
            ApplyHeld(id);
        }

        // ---- Everyone ----

        private void OnHeldChanged(ushort previous, ushort current) => ApplyHeld(current);

        // Puts the server's spell into this copy's PlayerCombat (a different one cancels a cast in progress).
        private void ApplyHeld(ushort value)
        {
            if (value == 0 || _player == null || Combat == null || Combat.Registry == null) return;
            if (!Combat.Registry.TryGet(new SpellId(value), out var spell)) return;
            if (!ReferenceEquals(_player.ActiveSpell, spell)) _player.SetSpell(spell);
            HeldChanged?.Invoke(new SpellId(value));
        }
    }
}

using System;
using System.Collections.Generic;
using HexFall.Player;
using HexFall.Player.Server;
using Unity.Netcode;
using UnityEngine;

namespace HexFall.Net
{
    // The pickups of a level in a networked match (DD-024: pickups are server-authoritative).
    //  - One scene-level object (a registered prefab placed in the scene), not one NetworkObject per pickup. Every
    //    machine finds the Pickup and SpellPickup objects of the scene when it spawns and gives each the id of its
    //    place in the hierarchy-ordered list (PickupOrder): the same scene gives the same ids everywhere.
    //  - Server: owns a ServerPickups (reach, availability, what each gives, respawn timers) and writes one ulong
    //    bit set, "which pickups are gone", whenever it changes. Nothing else writes it.
    //  - Everyone: shows that bit set. A taken pickup is hidden (and a spell pickup out of reach) until the server
    //    brings it back; its own respawn clock and effect are switched off (IPickupAuthority).
    //  - The owner's touch on an auto-collected pickup is forwarded to its NetworkLoadout, which asks the server;
    //    nothing is applied locally and nothing is predicted: the pickup vanishes when the server's word arrives.
    // Wire: the bit set is 8 bytes (so at most 64 pickups per level); a request is 1 byte (the id), a refusal 2.
    [DisallowMultipleComponent]
    public sealed class NetworkPickups : NetworkBehaviour, IPickupAuthority
    {
        [Tooltip("The list the server builds its SpellRegistry from, to turn a spell pickup into a SpellId.")]
        [SerializeField] private SpellRegistryAsset registryAsset;
        [SerializeField] private PickupSettings settings = new PickupSettings();
        [Tooltip("Seconds before the owner asks again about a pickup it keeps standing in (a refused or lost request).")]
        [SerializeField] private float retrySeconds = 0.5f;

        private sealed class Entry
        {
            public Component Component;
            public Pickup Pickup;
            public SpellPickup Spell;
            public PickupSpot Spot;
            public bool Gone;
        }

        private readonly NetworkVariable<ulong> _gone = new NetworkVariable<ulong>(
            0ul, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly Dictionary<Component, int> _ids = new Dictionary<Component, int>();
        private Entry[] _entries = Array.Empty<Entry>();
        private float[] _askAfter = Array.Empty<float>();
        private ServerPickups _server;
        private CombatClock _clock;

        // The hub of the spawned level (one per match); null before it spawns.
        public static NetworkPickups Current { get; private set; }

        public int Count => _entries.Length;

        // A pickup stays under the network's rule while the hub is spawned.
        public bool Governs => IsSpawned;

        public ServerPickups Server => _server;

        // Server: seconds on the shared combat clock (the one every combatant uses); 0 elsewhere.
        public float ServerNow => _clock != null ? _clock.Now(NetworkManager.ServerTime.Time) : 0f;

        // Raised on every machine when a pickup's availability changes: its id and whether it is gone now.
        public event Action<int, bool> AvailabilityChanged;

        // The id of a Pickup or SpellPickup of this level; -1 for anything else.
        public int IdOf(Component pickup) => pickup != null && _ids.TryGetValue(pickup, out var id) ? id : -1;

        public bool IsGone(int id) => id >= 0 && id < _entries.Length && ((_gone.Value >> id) & 1ul) != 0;

        public override void OnNetworkSpawn()
        {
            Current = this;
            Discover();
            foreach (var entry in _entries)
                if (entry.Pickup != null) entry.Pickup.Authority = this;
            _gone.OnValueChanged += OnGoneChanged;

            if (IsServer)
            {
                _clock = CombatClock.Acquire();
                BuildServer();
                NetworkManager.NetworkTickSystem.Tick += Refresh;
                Refresh();
            }
            Apply(_gone.Value, false);
        }

        public override void OnNetworkDespawn()
        {
            _gone.OnValueChanged -= OnGoneChanged;
            if (NetworkManager != null && NetworkManager.NetworkTickSystem != null) NetworkManager.NetworkTickSystem.Tick -= Refresh;
            if (ReferenceEquals(Current, this)) Current = null;
            foreach (var entry in _entries)
            {
                if (entry.Pickup != null)
                {
                    entry.Pickup.Authority = null;
                    entry.Pickup.ShowAvailability(true, false);
                }
                if (entry.Spell != null) entry.Spell.SetAvailable(true);
            }
            ReleaseClock();
            _server = null;
            _entries = Array.Empty<Entry>();
            _ids.Clear();
        }

        // The shared combat clock is counted by its users: give it back exactly once, whichever of despawn and
        // destroy comes first (a hub destroyed together with a stopped manager is never despawned).
        public override void OnDestroy()
        {
            ReleaseClock();
            base.OnDestroy();
        }

        private void ReleaseClock()
        {
            if (_clock == null) return;
            _clock = null;
            CombatClock.Release();
        }

        // ---- Finding the level's pickups ----

        private void Discover()
        {
            _ids.Clear();
            var found = new List<(PickupKey Key, Component Component)>();
            foreach (var pickup in FindObjectsByType<Pickup>(FindObjectsInactive.Include))
                found.Add((KeyOf(pickup), pickup));
            foreach (var pickup in FindObjectsByType<SpellPickup>(FindObjectsInactive.Include))
                found.Add((KeyOf(pickup), pickup));
            // A stable sort over a total order (scene, hierarchy path, component order), so the server and every
            // client number the same pickups the same way whatever order the engine hands them over in.
            found = PickupOrder.Sorted(found);
            var duplicate = PickupOrder.FirstDuplicate(found.ConvertAll(item => item.Key));
            if (duplicate >= 0)
                Debug.LogError($"Two pickups share one sort key ('{found[duplicate - 1].Component.name}' and '{found[duplicate].Component.name}'); " +
                    "their ids depend on discovery order and can differ between machines.", this);

            if (found.Count > ServerPickups.MaxPickups)
            {
                Debug.LogError($"The level has {found.Count} pickups; only the first {ServerPickups.MaxPickups} are networked.", this);
                found.RemoveRange(ServerPickups.MaxPickups, found.Count - ServerPickups.MaxPickups);
            }

            var registry = registryAsset != null ? registryAsset.Build() : null;
            if (registry == null && found.Exists(item => item.Component is SpellPickup))
                Debug.LogWarning("The pickup hub has no spell registry: its spell pickups will give nothing.", this);
            _entries = new Entry[found.Count];
            _askAfter = new float[found.Count];
            for (var i = 0; i < found.Count; i++)
            {
                var component = found[i].Component;
                var entry = new Entry { Component = component, Pickup = component as Pickup, Spell = component as SpellPickup };
                entry.Spot = entry.Pickup != null
                    ? new PickupSpot(entry.Pickup.Kind, SpellId.None, entry.Pickup.Amount, component.transform.position, ReachOf(component), entry.Pickup.RespawnSeconds)
                    : new PickupSpot(PickupKind.Spell, SpellIdOf(registry, entry.Spell), 0,
                        component.transform.position, ReachOf(component), entry.Spell.RespawnSeconds);
                _entries[i] = entry;
                _ids[component] = i;
            }
        }

        // The id of the spell a pickup offers. A spell the registry does not list (or a hub with no registry) gives
        // None, which the server cannot hand over, so the pickup would silently do nothing: say so.
        private SpellId SpellIdOf(SpellRegistry registry, SpellPickup pickup)
        {
            if (registry == null || pickup.Spell == null) return SpellId.None;
            var id = registry.IdOf(pickup.Spell);
            if (id == SpellId.None)
                Debug.LogWarning($"Spell pickup '{pickup.name}' offers '{pickup.Spell.name}', which is not in the spell registry: it will give nothing.", pickup);
            return id;
        }

        private static PickupKey KeyOf(Component component)
        {
            var scene = component.gameObject.scene;
            var order = System.Array.IndexOf(component.GetComponents<Component>(), component);
            return new PickupKey(scene.buildIndex, scene.path, PathOf(component.transform), order);
        }

        private static int[] PathOf(Transform transform)
        {
            var path = new List<int>();
            for (var t = transform; t != null; t = t.parent) path.Add(t.GetSiblingIndex());
            path.Reverse();
            return path.ToArray();
        }

        // The horizontal half extent of the pickup's trigger, which is how close a body has to get to touch it.
        private static float ReachOf(Component component)
        {
            var collider = component.GetComponent<Collider>();
            var radius = 1f;
            if (collider is SphereCollider sphere)
            {
                var scale = component.transform.lossyScale;
                radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            }
            else if (collider != null)
            {
                var extents = collider.bounds.extents;
                radius = Mathf.Max(extents.x, extents.z);
            }
            return radius > 0f ? radius : 1f;
        }

        // ---- Server ----

        private void BuildServer()
        {
            var spots = new PickupSpot[_entries.Length];
            for (var i = 0; i < spots.Length; i++) spots[i] = _entries[i].Spot;
            _server = new ServerPickups(spots, settings);
        }

        // Server: judges one request to take pickup `id` for `who`. Public so the host test can drive the server path
        // without a second process; the owner's RPC calls it with exactly the id that came over the wire.
        public PickupResult Collect(int id, NetworkLoadout who)
        {
            if (!IsServer || _server == null || who == null) return PickupResult.UnknownPickup;
            var combatant = who.Combat != null ? who.Combat.Combatant : null;
            if (combatant == null) return PickupResult.UnknownPickup;
            var result = _server.TryCollect(id, combatant, who.transform.position, ServerNow);
            if (result == PickupResult.Collected) Refresh();
            return result;
        }

        // Server: writes the "gone" bit set when it differs from what is replicated (respawns clear bits with time).
        public void Refresh()
        {
            if (!IsServer || !IsSpawned || _server == null) return;
            var mask = _server.GoneMask(ServerNow);
            if (mask == _gone.Value) return;
            _gone.Value = mask;
            Apply(mask, true);
        }

        // ---- Everyone ----

        private void OnGoneChanged(ulong previous, ulong current) => Apply(current, true);

        private void Apply(ulong mask, bool feedback)
        {
            for (var i = 0; i < _entries.Length; i++)
            {
                var entry = _entries[i];
                var gone = ((mask >> i) & 1ul) != 0;
                if (entry.Gone == gone) continue;
                entry.Gone = gone;
                if (entry.Pickup != null) entry.Pickup.ShowAvailability(!gone, feedback);
                if (entry.Spell != null) entry.Spell.SetAvailable(!gone);
                AvailabilityChanged?.Invoke(i, gone);
            }
        }

        // IPickupAuthority: a body touched an auto-collected pickup on this machine. Only the owner of a spawned
        // wizard asks the server, and not about a pickup that is gone or was asked about a moment ago.
        public void Touched(Pickup pickup, GameObject collector)
        {
            if (!IsSpawned || collector == null || !NetworkMatchState.PlayAllowed) return;
            var loadout = collector.GetComponentInParent<NetworkLoadout>();
            if (loadout == null || !loadout.IsSpawned || !loadout.IsOwner) return;
            var id = IdOf(pickup);
            if (id < 0 || IsGone(id) || Time.time < _askAfter[id]) return;
            _askAfter[id] = Time.time + Mathf.Max(0f, retrySeconds);
            loadout.RequestPickup((byte)id);
        }
    }
}

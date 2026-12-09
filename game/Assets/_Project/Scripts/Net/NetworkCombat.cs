using System;
using System.Collections.Generic;
using HexFall.Player;
using HexFall.Player.Server;
using HexFall.Player.Spells;
using Unity.Netcode;
using UnityEngine;

namespace HexFall.Net
{
    // The cast pipeline of one networked wizard (DD-024, DD-025): the server simulates every cast, the clients
    // only draw.
    //  - Owner: PlayerCombat hands its shots, channel and parry to this relay (ICombatRelay) instead of damaging
    //    locally. Each becomes a small owner-only RPC (CastRequestMsg 24 bytes, ChannelAimMsg 20 bytes at 10 Hz
    //    while channelling, a 2 byte channel end, an empty parry). The owner still plays its cast animation, sound
    //    and a cosmetic bolt or beam at once, so casting feels instant.
    //  - Server (every player's copy, no input and no camera): ServerCaster validates the request against a
    //    ServerCombatant and starts the cast on its own SpellCaster, which owns the cooldown and the channel
    //    ticks. An accepted shot becomes a ServerProjectile flown with the pure ProjectileFlight and swept
    //    against the server's physics each network tick; a channel traces its beam along the owner's streamed
    //    aim at the spell's tick rate. A hit is applied to the target's combatant (HitResolution), raises HitDetected (the hook
    //    for eliminations and score, U4) and is broadcast with the damage taken and the shield grade (NetworkVitals).
    //  - Other clients: the accepted cast is broadcast (CastBroadcastMsg 28 bytes, server-only invoke) and each
    //    draws a replica bolt fast-forwarded by the time since the server tick it started on, cut where the server
    //    says it struck (HitMsg 29 bytes). A channel's replica beam follows the aim the server forwards.
    //  - A refused cast tells its owner, which cancels the cosmetic bolt (CastRejectedRpc).
    // Time: the combat domain takes float seconds, so the server converts NetworkManager.ServerTime.Time (a
    // double) to seconds since the session started through the shared CombatClock.
    // Permissions: owner->server RPCs are InvokePermission.Owner, server->client RPCs InvokePermission.Server;
    // without them any client could cast for another player or fake a hit.
    [DisallowMultipleComponent]
    public sealed class NetworkCombat : NetworkBehaviour, ICombatRelay, ICombatTarget
    {
        [Tooltip("The list the server and every client build their SpellRegistry from.")]
        [SerializeField] private SpellRegistryAsset registryAsset;
        [SerializeField] private CastValidationSettings validation = new CastValidationSettings();
        [SerializeField] private CombatantSettings combatant = new CombatantSettings();
        [SerializeField] private ServerCasterSettings caster = new ServerCasterSettings();
        [Tooltip("Height above the player's pivot where the server expects a cast to start (the muzzle).")]
        [SerializeField] private float serverMuzzleHeight = 1.3f;
        [Tooltip("Seconds between the owner's aim updates while a channel runs.")]
        [SerializeField] private float channelAimIntervalSeconds = 0.1f;
        [Tooltip("Most shots of one player the server keeps in flight; the oldest is dropped past it.")]
        [SerializeField] private int maxProjectiles = 32;
        [Tooltip("Largest elapsed time a replica fast-forwards by.")]
        [SerializeField] private float maxReplicaCatchUpSeconds = 2f;

        private const int MaxTrackedBolts = 64;

        private PlayerCombat _combat;
        private SpellRegistry _registry;

        // Owner state.
        private ushort _lastCastId;
        private ushort _ownChannelId;
        private float _nextAimTime;

        // Server state.
        private CombatClock _clock;
        private ServerCombatant _combatant;
        private ServerCaster _caster;
        private readonly List<ServerProjectile> _projectiles = new List<ServerProjectile>();

        // Client state: the bolts of this player's casts that a later message can cut or cancel, and the beam of
        // a channel this copy draws.
        private readonly Dictionary<int, TrackedBolt> _bolts = new Dictionary<int, TrackedBolt>();
        private ushort _drawnChannelId;
        private SpellDefinition _drawnChannelSpell;
        private Vector3 _replicaOrigin;
        private Vector3 _replicaDirection = Vector3.forward;

        private readonly struct TrackedBolt
        {
            public readonly Bolt Bolt;
            public readonly int LaunchId;

            public TrackedBolt(Bolt bolt, int launchId)
            {
                Bolt = bolt;
                LaunchId = launchId;
            }
        }

        public SpellRegistryAsset RegistryAsset => registryAsset;

        // The spells this match knows, built from the asset once the player spawned. Null before that.
        public SpellRegistry Registry => _registry;

        // The id this player has in a HitRecord (a server-side combatant id).
        public ulong CombatId => NetworkObjectId;

        // Server: the authoritative combat state and the caster that judges its casts. Null elsewhere.
        public ServerCombatant Combatant => _combatant;

        public ServerCaster ServerCaster => _caster;

        // Server: how many of this player's shots are in the air.
        public int ProjectilesInFlight => _projectiles.Count;

        // Server: a cast of this player struck something. Raised after the damage was applied and before the hit is
        // broadcast; hit.Record says what the target took and hit.Outcome whether it was eliminated.
        public event Action<ServerHit> HitDetected;

        // Server: a cast was refused, with the reason (the owner is told as well).
        public event Action<ushort, CastRejection> CastRefused;

        private CombatRole Roles => CombatRoles.Resolve(IsSpawned, IsServer, IsClient, IsOwner);

        // ICombatRelay: only a spawned owner relays; offline and every other copy leave PlayerCombat alone.
        public bool Relaying => Roles.Relays;

        // Server: seconds on the shared combat clock; 0 where there is no server simulation.
        public float ServerNow => _clock != null ? _clock.Now(NetworkManager.ServerTime.Time) : 0f;

        // How long this player's shield guard stays up (the server's setting; clients use it to draw the sphere).
        public float GuardSeconds => combatant.guardSeconds;

        public NetworkVitals Vitals => _vitals != null ? _vitals : (_vitals = GetComponent<NetworkVitals>());
        private NetworkVitals _vitals;

        public override void OnNetworkSpawn()
        {
            _combat = GetComponent<PlayerCombat>();
            _registry = registryAsset != null ? registryAsset.Build() : null;
            if (_registry == null) Debug.LogError("NetworkCombat has no spell registry asset: casts cannot be relayed or simulated.", this);
            RefreshRelay();
            if (Roles.Simulates && _registry != null) StartServer();
        }

        public override void OnNetworkDespawn()
        {
            if (_combat != null && ReferenceEquals(_combat.Relay, this)) _combat.Relay = null;
            StopServer();
            ClearBolts();
            EndDrawnChannel();
            _ownChannelId = 0;
        }

        public override void OnGainedOwnership() => RefreshRelay();

        public override void OnLostOwnership() => RefreshRelay();

        private void RefreshRelay()
        {
            if (_combat == null) return;
            if (Roles.Relays && _registry != null) _combat.Relay = this;
            else if (ReferenceEquals(_combat.Relay, this)) _combat.Relay = null;
        }

        // ---- Owner: what PlayerCombat reports ----

        public ushort ShotFired(SpellDefinition spell, Vector3 origin, Vector3 direction, float charge, int shotIndex, Bolt cosmetic)
        {
            // The shots of a burst belong to one cast; every other shot is a cast of its own.
            var castId = shotIndex > 0 && _lastCastId != 0 ? _lastCastId : NextCastId();
            Track(castId, (byte)shotIndex, cosmetic);
            CastRpc(new CastRequestMsg
            {
                CastId = castId,
                Spell = SpellIdOf(spell).Value,
                Origin = origin,
                Direction = PackedDirection.From(direction),
                Charge = CastWire.PackCharge(charge),
                ShotIndex = (byte)Mathf.Clamp(shotIndex, 0, byte.MaxValue),
            });
            return castId;
        }

        public void ChannelStarted(SpellDefinition spell, Vector3 origin, Vector3 aimPoint)
        {
            var castId = NextCastId();
            _ownChannelId = castId;
            _drawnChannelId = castId;
            _drawnChannelSpell = spell ?? _registry.Base;
            _nextAimTime = Time.time + channelAimIntervalSeconds;
            CastRpc(new CastRequestMsg
            {
                CastId = castId,
                Spell = SpellIdOf(spell).Value,
                Origin = origin,
                Direction = PackedDirection.From(BeamTrace.DirectionTo(origin, aimPoint)),
            });
        }

        public void ChannelEnded()
        {
            if (_ownChannelId == 0) return;
            var castId = _ownChannelId;
            _ownChannelId = 0;
            if (_drawnChannelId == castId) _drawnChannelId = 0;
            ChannelEndRpc(castId);
        }

        public void ParryPressed() => ParryRpc();

        public void ChargeStarted() => ChargeStartRpc();

        private void Update()
        {
            if (_ownChannelId == 0 || !IsSpawned || !IsOwner || _combat == null) return;
            if (Time.time < _nextAimTime) return;
            _nextAimTime = Time.time + channelAimIntervalSeconds;
            var origin = _combat.CastPoint;
            ChannelAimRpc(new ChannelAimMsg
            {
                CastId = _ownChannelId,
                Origin = origin,
                Direction = PackedDirection.From(BeamTrace.DirectionTo(origin, _combat.AimTarget)),
            });
        }

        private ushort NextCastId() => _lastCastId = CastWire.NextCastId(_lastCastId);

        private SpellId SpellIdOf(SpellDefinition spell) => _registry.IdOf(spell ?? _registry.Base);

        // ---- Owner -> server RPCs ----

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void CastRpc(CastRequestMsg message) => ReceiveCast(message);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ChannelAimRpc(ChannelAimMsg message) => ReceiveChannelAim(message);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ChannelEndRpc(ushort castId) => ReceiveChannelEnd(castId);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ParryRpc() => ReceiveParry();

        // The owner began charging: no payload, the server stamps it with its own arrival time.
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ChargeStartRpc() => ReceiveChargeStart();

        // ---- Server ----

        private void StartServer()
        {
            _clock = CombatClock.Acquire();
            _combatant = new ServerCombatant(NetworkObjectId, _registry, combatant);
            _caster = new ServerCaster(_combatant, new CastValidator(validation), caster);
            _caster.ChannelTicked += OnChannelTick;
            _caster.ChannelEnded += OnChannelEnd;
            NetworkManager.NetworkTickSystem.Tick += OnServerTick;
        }

        private void StopServer()
        {
            if (_caster == null) return;
            if (NetworkManager != null && NetworkManager.NetworkTickSystem != null) NetworkManager.NetworkTickSystem.Tick -= OnServerTick;
            _caster.ChannelTicked -= OnChannelTick;
            _caster.ChannelEnded -= OnChannelEnd;
            _caster = null;
            _combatant = null;
            _projectiles.Clear();
            CombatClock.Release();
            _clock = null;
        }

        private Vector3 ServerOrigin() => transform.position + Vector3.up * serverMuzzleHeight;

        // Server: judges one cast request. Public so the host test (and U3) can drive the server path without a
        // second process; the RPC calls it with exactly the message that came over the wire.
        public CastRejection ReceiveCast(CastRequestMsg message)
        {
            if (_caster == null) return CastRejection.UnknownSpell;
            CastRejection rejection;
            var now = ServerNow;
            var request = new CastRequest(new SpellId(message.Spell), message.Origin, message.Direction.ToVector3(),
                CastWire.UnpackCharge(message.Charge));

            if (!NetworkMatchState.PlayAllowed)
            {
                // The match waits for players: nothing is cast yet. The ordinary refusal path tells the owner.
                rejection = CastRejection.MatchNotRunning;
            }
            else if (message.CastId == 0)
            {
                rejection = CastRejection.OutOfSequence;
            }
            else if (_registry.TryGet(request.Spell, out var spell) && spell.Pattern == CastPattern.Channel)
            {
                rejection = _caster.TryStartChannel(message.CastId, request, ServerOrigin(), now);
                if (rejection == CastRejection.None) Broadcast(message);
            }
            else
            {
                var verdict = _caster.TryShot(message.CastId, message.ShotIndex, request, ServerOrigin(), now);
                rejection = verdict.Rejection;
                if (verdict.Accepted)
                {
                    LaunchProjectile(message, request, verdict);
                    // The replicas draw the charge the server accepted, not the one the client claimed.
                    message.Charge = CastWire.PackCharge(verdict.Charge);
                    Broadcast(message);
                }
            }

            if (rejection != CastRejection.None)
            {
                CastRefused?.Invoke(message.CastId, rejection);
                CastRejectedRpc(message.CastId, message.ShotIndex, (byte)rejection);
            }
            return rejection;
        }

        public bool ReceiveChannelAim(ChannelAimMsg message)
        {
            if (_caster == null) return false;
            if (!_caster.UpdateAim(message.CastId, message.Origin, message.Direction.ToVector3(), ServerOrigin())) return false;
            ReplicaChannelAimRpc(message);
            return true;
        }

        public bool ReceiveChannelEnd(ushort castId) => _caster != null && _caster.EndChannel(castId, ServerNow);

        public bool ReceiveParry()
        {
            if (_caster == null || !NetworkMatchState.PlayAllowed || !_caster.Parry(ServerNow)) return false;
            if (Vitals != null) Vitals.Refresh(); // the guard and the spent charge reach everyone now, not on the next tick
            return true;
        }

        public bool ReceiveChargeStart()
        {
            if (_caster == null || !NetworkMatchState.PlayAllowed) return false;
            _caster.ChargeStarted(ServerNow);
            return true;
        }

        private void LaunchProjectile(CastRequestMsg message, CastRequest request, ShotVerdict verdict)
        {
            var prefab = _combat != null ? _combat.ProjectilePrefabFor(verdict.Spell) : null;
            var radius = prefab != null ? prefab.BaseRadius : 0.15f;
            var lifetime = prefab != null ? prefab.DefaultLifetimeSeconds : 3f;
            if (_projectiles.Count >= Mathf.Max(1, maxProjectiles)) _projectiles.RemoveAt(0);
            _projectiles.Add(new ServerProjectile(message.CastId, request.Spell, verdict.Spell, gameObject, request.Origin, request.Direction,
                verdict.Charge, verdict.Damage, radius, lifetime, message.ShotIndex));
        }

        private void Broadcast(CastRequestMsg message)
        {
            ReplicaCastRpc(new CastBroadcastMsg
            {
                CastId = message.CastId,
                Spell = message.Spell,
                Origin = message.Origin,
                Direction = message.Direction,
                Charge = message.Charge,
                ShotIndex = message.ShotIndex,
                Tick = NetworkManager.ServerTime.Tick,
            });
        }

        private void OnServerTick()
        {
            if (_caster == null) return;
            _caster.Tick(ServerNow);
            var dt = NetworkManager.ServerTime.FixedDeltaTime;
            for (var i = _projectiles.Count - 1; i >= 0; i--)
            {
                var projectile = _projectiles[i];
                if (!projectile.Advance(dt, out var impact)) continue;
                _projectiles.RemoveAt(i);
                if (impact.Hit)
                    ReportHit(projectile.CastId, projectile.ShotIndex, projectile.Spell, projectile.Damage, impact.Collider, impact.Point, impact.Normal);
            }
        }

        // One tick of a channel: the beam is traced along the owner's latest aim, and what it meets is a hit.
        private void OnChannelTick(ushort castId, int damage)
        {
            var spell = _caster.ChannelSpell;
            if (spell == null) return;
            var origin = _caster.AimOrigin;
            var direction = _caster.AimDirection;
            var segment = BeamCast.Trace(gameObject, origin, direction, spell.Channel.rangeMeters, out var nearest);
            if (!segment.Hit) return;
            var point = nearest.distance <= 0f ? origin : nearest.point;
            var normal = nearest.distance <= 0f ? -direction : nearest.normal;
            ReportHit(castId, 0, _registry.IdOf(spell), damage, nearest.collider, point, normal);
        }

        private void OnChannelEnd(ushort castId, float seconds) => ReplicaChannelEndRpc(castId);

        private void ReportHit(ushort castId, byte shotIndex, SpellId spell, int damage, Collider collider, Vector3 point, Vector3 normal)
        {
            var target = collider != null ? collider.GetComponentInParent<ICombatTarget>() : null;
            var record = new HitRecord(CombatId, target != null ? target.CombatId : HitRecord.World, spell, damage, point, normal, ParryGrade.None);
            // The server applies the hit: the target's combatant judges the shield at server time and takes the
            // damage, and the record carries what it took and the grade (a hit on the world changes nothing).
            var struck = target as NetworkCombat;
            record = HitResolution.Resolve(record, struck != null ? struck.Combatant : null, ServerNow, out var outcome);
            if (struck != null && struck.Vitals != null) struck.Vitals.Refresh();
            var hit = new ServerHit(record, target, castId, shotIndex) { Outcome = outcome };
            HitDetected?.Invoke(hit);
            var final = hit.Record;
            HitRpc(new HitMsg
            {
                CastId = castId,
                ShotIndex = shotIndex,
                Target = final.Target,
                Point = final.Point,
                Normal = PackedDirection.From(final.Normal),
                Damage = (ushort)Mathf.Clamp(final.Damage, 0, ushort.MaxValue),
                Result = (byte)final.Result,
                Spell = spell.Value,
            });
        }

        // ---- Server -> client RPCs ----

        // To every client but the caster. A dedicated server receives it too (it is not the owner) and ignores it.
        [Rpc(SendTo.NotOwner, InvokePermission = RpcInvokePermission.Server)]
        private void ReplicaCastRpc(CastBroadcastMsg message) => DrawReplica(message);

        [Rpc(SendTo.NotOwner, InvokePermission = RpcInvokePermission.Server)]
        private void ReplicaChannelAimRpc(ChannelAimMsg message) => AimReplicaChannel(message);

        [Rpc(SendTo.NotOwner, InvokePermission = RpcInvokePermission.Server)]
        private void ReplicaChannelEndRpc(ushort castId) => EndReplicaChannel(castId);

        // To every client, the caster included (its cosmetic bolt is cut where the server says it struck).
        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void HitRpc(HitMsg message) => ShowHit(message);

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void CastRejectedRpc(ushort castId, byte shotIndex, byte reason) => HandleRejected(castId, shotIndex, (CastRejection)reason);

        // ---- Clients ----

        private void DrawReplica(CastBroadcastMsg message)
        {
            if (!IsClient || IsOwner || _registry == null || _combat == null) return;
            if (!_registry.TryGet(new SpellId(message.Spell), out var spell)) return;
            var direction = message.Direction.ToVector3();
            if (direction == Vector3.zero) return;

            if (spell.Pattern == CastPattern.Channel)
            {
                BeginReplicaChannel(message.CastId, spell, message.Origin, direction);
                return;
            }
            var elapsed = ElapsedSince(message.Tick);
            var bolt = _combat.LaunchCosmetic(spell, message.Origin, direction, CastWire.UnpackCharge(message.Charge), BoltMode.Replica, elapsed);
            Track(message.CastId, message.ShotIndex, bolt);
        }

        private float ElapsedSince(int tick)
        {
            var started = new NetworkTime(NetworkManager.ServerTime.TickRate, tick).Time;
            return Mathf.Clamp((float)(NetworkManager.ServerTime.Time - started), 0f, maxReplicaCatchUpSeconds);
        }

        private void BeginReplicaChannel(ushort castId, SpellDefinition spell, Vector3 origin, Vector3 direction)
        {
            var beam = _combat.Beam;
            if (beam == null) return;
            EndDrawnChannel();
            _drawnChannelId = castId;
            _drawnChannelSpell = spell;
            _replicaOrigin = origin;
            _replicaDirection = direction;
            beam.Begin(gameObject, spell, () => _replicaOrigin, () => _replicaOrigin + _replicaDirection * 100f);
        }

        private void AimReplicaChannel(ChannelAimMsg message)
        {
            if (!IsClient || IsOwner || message.CastId != _drawnChannelId) return;
            var direction = message.Direction.ToVector3();
            if (direction == Vector3.zero) return;
            _replicaOrigin = message.Origin;
            _replicaDirection = direction;
        }

        private void EndReplicaChannel(ushort castId)
        {
            if (!IsClient || IsOwner || castId != _drawnChannelId) return;
            EndDrawnChannel();
        }

        private void EndDrawnChannel()
        {
            if (_drawnChannelId == 0) return;
            _drawnChannelId = 0;
            _drawnChannelSpell = null;
            if (_combat != null && _combat.Beam != null && !IsOwner) _combat.Beam.End();
        }

        // The server says a cast of this player struck: cut its bolt at the point, or show a beam's impact there.
        private void ShowHit(HitMsg message)
        {
            if (!IsClient) return;
            var normal = message.Normal.ToVector3();
            var damageable = message.Target != HitRecord.World;
            // The victim's feedback (parry pulse, hit numbers): every client tells the struck player's view.
            if (damageable && NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(message.Target, out var struck))
            {
                var vitals = struck.GetComponent<NetworkVitals>();
                if (vitals != null)
                {
                    SpellDefinition hitSpell = null;
                    if (_registry != null) _registry.TryGet(new SpellId(message.Spell), out hitSpell);
                    vitals.ShowHit((ParryGrade)message.Result, message.Damage, new HitInfo(message.Damage, gameObject, message.Point, normal, hitSpell));
                }
            }
            if (_bolts.TryGetValue(BoltKey(message.CastId, message.ShotIndex), out var tracked))
            {
                _bolts.Remove(BoltKey(message.CastId, message.ShotIndex));
                if (tracked.Bolt != null) tracked.Bolt.CutAt(tracked.LaunchId, message.Point, normal, damageable);
                return;
            }
            if (message.CastId == _drawnChannelId && _drawnChannelSpell != null)
                SpawnImpactEffects(_drawnChannelSpell, damageable, message.Point, normal);
        }

        private static void SpawnImpactEffects(SpellDefinition spell, bool damageable, Vector3 point, Vector3 normal)
        {
            var rotation = normal.sqrMagnitude > 0f ? Quaternion.LookRotation(normal) : Quaternion.identity;
            foreach (var prefab in HitEffectPlan.Select(damageable, spell.Effects))
                Instantiate(prefab, point, rotation);
        }

        // The server refused the cast: its cosmetic bolt, or the beam, vanishes.
        private void HandleRejected(ushort castId, byte shotIndex, CastRejection reason)
        {
            Debug.LogWarning($"Cast {castId} was refused by the server ({reason}).", this);
            if (_bolts.TryGetValue(BoltKey(castId, shotIndex), out var tracked))
            {
                _bolts.Remove(BoltKey(castId, shotIndex));
                if (tracked.Bolt != null) tracked.Bolt.Cancel(tracked.LaunchId);
            }
            if (castId == _ownChannelId)
            {
                _ownChannelId = 0;
                if (_drawnChannelId == castId) _drawnChannelId = 0;
                if (_combat != null && _combat.Beam != null) _combat.Beam.End();
            }
        }

        private static int BoltKey(ushort castId, byte shotIndex) => (castId << 8) | shotIndex;

        private void Track(ushort castId, byte shotIndex, Bolt bolt)
        {
            if (bolt == null) return;
            if (_bolts.Count >= MaxTrackedBolts) PruneBolts();
            _bolts[BoltKey(castId, shotIndex)] = new TrackedBolt(bolt, bolt.LaunchId);
        }

        // Drops the entries whose bolt already ended (a pooled bolt that flew on is a different flight).
        private void PruneBolts()
        {
            var dead = new List<int>();
            foreach (var pair in _bolts)
                if (pair.Value.Bolt == null || !pair.Value.Bolt.IsFlying || pair.Value.Bolt.LaunchId != pair.Value.LaunchId) dead.Add(pair.Key);
            foreach (var key in dead) _bolts.Remove(key);
            if (_bolts.Count >= MaxTrackedBolts) _bolts.Clear();
        }

        private void ClearBolts() => _bolts.Clear();
    }
}

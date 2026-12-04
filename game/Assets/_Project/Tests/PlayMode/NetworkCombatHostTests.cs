using System.Collections;
using System.Collections.Generic;
using HexFall.Net;
using HexFall.Player;
using HexFall.Player.Server;
using HexFall.Player.Spells;
using NUnit.Framework;
using Unity.Cinemachine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.TestTools;

namespace HexFall.Net.Tests
{
    // The server cast path with a real in-process host: the host's own player casts through the same entry the
    // RPC calls, the server validates it, simulates the shot or beam against its physics and reports the hit.
    // A second process (MPPM) is needed to see replicas on another client; this proves the server half.
    public class NetworkCombatHostTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab";

        private sealed class TargetProbe : MonoBehaviour, ICombatTarget
        {
            public ulong Id = 99ul;
            public ulong CombatId => Id;
        }

        private GameObject _managerObject;
        private GameObject _cameraObject;
        private readonly List<GameObject> _made = new List<GameObject>();
        private NetworkCombat _combat;
        private SpellRegistry _registry;

        [TearDown]
        public void TearDown()
        {
            if (NetworkManager.Singleton != null) NetworkManager.Singleton.Shutdown();
            if (_managerObject != null) Object.DestroyImmediate(_managerObject);
            if (_cameraObject != null) Object.DestroyImmediate(_cameraObject);
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        private IEnumerator StartHost(int port)
        {
#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#else
            GameObject prefab = null;
#endif
            Assert.IsNotNull(prefab, "networked wizard prefab missing");
            _cameraObject = new GameObject("TestCamera");
            _cameraObject.AddComponent<CinemachineCamera>();
            _managerObject = new GameObject("TestNetworkManager");
            var manager = _managerObject.AddComponent<NetworkManager>();
            var transport = _managerObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", TestPorts.For(port));
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = prefab };
            Assert.IsTrue(manager.StartHost());

            var player = manager.LocalClient?.PlayerObject;
            for (var i = 0; i < 60 && (player == null || player.GetComponent<NetworkCombat>().ServerCaster == null); i++)
            {
                yield return null;
                player = manager.LocalClient?.PlayerObject;
            }
            Assert.IsNotNull(player, "host player was not spawned");
            _combat = player.GetComponent<NetworkCombat>();
            Assert.IsNotNull(_combat.ServerCaster, "the server side of the combat did not start");
            _registry = _combat.RegistryAsset.Build();
            yield return null;
        }

        private Vector3 Muzzle => _combat.transform.position + Vector3.up * 1.3f;

        private Vector3 Forward
        {
            get
            {
                var f = _combat.transform.forward;
                f.y = 0f;
                return f.normalized;
            }
        }

        private GameObject Wall(Vector3 centre, bool asTarget)
        {
            var wall = new GameObject("Wall");
            wall.transform.position = centre;
            wall.transform.rotation = Quaternion.LookRotation(Forward);
            wall.AddComponent<BoxCollider>().size = new Vector3(6f, 6f, 0.2f);
            if (asTarget) wall.AddComponent<TargetProbe>();
            _made.Add(wall);
            Physics.SyncTransforms();
            return wall;
        }

        private CastRequestMsg Request(SpellDefinition spell, ushort castId, Vector3 direction) => new CastRequestMsg
        {
            CastId = castId,
            Spell = _registry.IdOf(spell).Value,
            Origin = Muzzle,
            Direction = PackedDirection.From(direction),
        };

        private IEnumerator WaitFor(System.Func<bool> condition, float seconds = 3f)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator A_cast_from_the_host_player_is_validated_simulated_and_hits_a_target_hurtbox()
        {
            yield return StartHost(7793);
            Wall(Muzzle + Forward * 6f, asTarget: true);
            var hits = new List<ServerHit>();
            _combat.HitDetected += hits.Add;

            Assert.AreSame(_combat, _combat.GetComponent<PlayerCombat>().Relay, "the owner's PlayerCombat relays to the server");
            var verdict = _combat.ReceiveCast(Request(_registry.Base, 1, Forward));
            Assert.AreEqual(CastRejection.None, verdict);

            yield return WaitFor(() => hits.Count > 0);

            Assert.AreEqual(1, hits.Count, "one shot, one hit record");
            var record = hits[0].Record;
            Assert.AreEqual(_combat.CombatId, record.Attacker);
            Assert.AreEqual(99ul, record.Target);
            Assert.AreEqual(_registry.BaseId, record.Spell);
            Assert.AreEqual(_registry.Base.Damage, record.Damage, "damage comes from the spell, not from the client");
            Assert.AreEqual(Vector3.Dot(record.Point - Muzzle, Forward), 5.9f, 0.3f, "the front face of the wall");
            Assert.AreEqual(0, _combat.ProjectilesInFlight, "the projectile is gone after its hit");
        }

        [UnityTest]
        public IEnumerator A_shot_that_meets_only_the_world_reports_a_world_hit()
        {
            yield return StartHost(7794);
            Wall(Muzzle + Forward * 4f, asTarget: false);
            var hits = new List<ServerHit>();
            _combat.HitDetected += hits.Add;

            Assert.AreEqual(CastRejection.None, _combat.ReceiveCast(Request(_registry.Base, 1, Forward)));
            yield return WaitFor(() => hits.Count > 0);

            Assert.AreEqual(1, hits.Count);
            Assert.IsTrue(hits[0].Record.HitsWorld);
            Assert.IsNull(hits[0].Target);
        }

        [UnityTest]
        public IEnumerator A_second_cast_inside_the_cooldown_is_refused_and_a_forged_origin_is_refused()
        {
            yield return StartHost(7795);
            var refused = new List<CastRejection>();
            _combat.CastRefused += (id, reason) => refused.Add(reason);

            Assert.AreEqual(CastRejection.None, _combat.ReceiveCast(Request(_registry.Base, 1, Forward)));
            Assert.AreEqual(CastRejection.NotReady, _combat.ReceiveCast(Request(_registry.Base, 2, Forward)));

            var forged = Request(_registry.Base, 3, Forward);
            forged.Origin = Muzzle + Vector3.right * 40f;
            yield return WaitFor(() => false, 0.7f);
            Assert.AreEqual(CastRejection.OriginTooFar, _combat.ReceiveCast(forged));
            CollectionAssert.AreEqual(new[] { CastRejection.NotReady, CastRejection.OriginTooFar }, refused);
        }

        // A cosmetic bolt the owner would have launched for its own shot, aimed away from everything so only a
        // server message can end it early.
        private Bolt OwnCosmeticBolt()
        {
            var bolt = _combat.GetComponent<PlayerCombat>().LaunchCosmetic(_registry.Base, Muzzle, Vector3.up, 0f, BoltMode.Cosmetic, 0f);
            Assert.IsNotNull(bolt, "the wizard has a bolt prefab");
            Assert.IsTrue(bolt.IsFlying);
            return bolt;
        }

        [UnityTest]
        public IEnumerator A_refused_cast_cancels_the_owners_cosmetic_bolt()
        {
            yield return StartHost(7797);
            var bolt = OwnCosmeticBolt();
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("refused by the server"));

            // A forged origin: the server refuses and tells the owner (an in-process host receives its own RPC).
            _combat.ShotFired(_registry.Base, Muzzle + Vector3.right * 40f, Forward, 0f, 0, bolt);
            yield return WaitFor(() => !bolt.IsFlying, 1f);

            Assert.IsFalse(bolt.IsFlying, "the refusal cancelled the cosmetic bolt");
            Assert.AreEqual(0, _combat.ProjectilesInFlight, "nothing was simulated");
        }

        [UnityTest]
        public IEnumerator A_server_hit_cuts_the_tracked_bolt_at_the_hit_point()
        {
            yield return StartHost(7798);
            Wall(Muzzle + Forward * 6f, asTarget: true);
            var hits = new List<ServerHit>();
            _combat.HitDetected += hits.Add;
            var bolt = OwnCosmeticBolt();

            _combat.ShotFired(_registry.Base, Muzzle, Forward, 0f, 0, bolt);
            yield return WaitFor(() => hits.Count > 0);

            Assert.AreEqual(1, hits.Count);
            Assert.IsFalse(bolt.IsFlying, "the hit message cut the bolt");
            Assert.AreEqual(0f, Vector3.Distance(bolt.transform.position, hits[0].Record.Point), 0.05f, "it stops where the server says it struck");
        }

        [UnityTest]
        public IEnumerator The_shots_of_a_relayed_burst_reuse_the_cast_id_and_a_new_burst_gets_a_new_one()
        {
            yield return StartHost(7799);
            var earth = _registry.Base;
            for (ushort id = 1; _registry.TryGet(new SpellId(id), out var spell); id++)
                if (spell.Pattern == CastPattern.Burst) earth = spell;
            Assert.AreEqual(CastPattern.Burst, earth.Pattern, "the registry has a burst spell");
            Assert.IsTrue(_combat.Combatant.Hold(_registry.IdOf(earth), 0f));
            var refused = new List<CastRejection>();
            _combat.CastRefused += (id, reason) => refused.Add(reason);

            var first = _combat.ShotFired(earth, Muzzle, Forward, 0f, 0, null);
            yield return WaitFor(() => false, earth.Burst.intervalSeconds);
            var second = _combat.ShotFired(earth, Muzzle, Forward, 0f, 1, null);

            Assert.AreEqual(first, second, "follow-up shots belong to the cast that started the burst");
            CollectionAssert.IsEmpty(refused, "the server accepted the follow-up as part of the same cast");
            Assert.AreNotEqual(first, _combat.ShotFired(_registry.Base, Muzzle, Forward, 0f, 0, null), "a shot that starts a cast gets a new id");
        }

        [UnityTest]
        public IEnumerator The_charge_start_message_reaches_the_server_caster()
        {
            yield return StartHost(7800);
            Assert.IsFalse(_combat.ServerCaster.ChargeSeen);

            _combat.ChargeStarted();
            yield return WaitFor(() => _combat.ServerCaster.ChargeSeen, 1f);

            Assert.IsTrue(_combat.ServerCaster.ChargeSeen);
        }

        [UnityTest]
        public IEnumerator A_channel_ticks_the_beam_against_the_streamed_aim_and_ends_on_request()
        {
            yield return StartHost(7796);
            Wall(Muzzle + Forward * 8f, asTarget: true);
            var water = _registry.Base;
            for (ushort id = 1; _registry.TryGet(new SpellId(id), out var spell); id++)
                if (spell.Pattern == CastPattern.Channel) water = spell;
            Assert.AreEqual(CastPattern.Channel, water.Pattern, "the registry has a channel spell");
            Assert.IsTrue(_combat.Combatant.Hold(_registry.IdOf(water), 0f));
            var hits = new List<ServerHit>();
            _combat.HitDetected += hits.Add;

            Assert.AreEqual(CastRejection.None, _combat.ReceiveCast(Request(water, 1, Forward)));
            Assert.IsTrue(_combat.ServerCaster.IsChannelling);
            yield return WaitFor(() => hits.Count >= 2, 4f);

            Assert.GreaterOrEqual(hits.Count, 2, "the beam hits at the spell's tick rate");
            Assert.AreEqual(99ul, hits[0].Record.Target);
            Assert.AreEqual(water.Channel.damagePerTick, hits[0].Record.Damage);

            Assert.IsTrue(_combat.ReceiveChannelEnd(1));
            Assert.IsFalse(_combat.ServerCaster.IsChannelling);
            var count = hits.Count;
            yield return WaitFor(() => false, 0.6f);
            Assert.AreEqual(count, hits.Count, "no more ticks after the channel ended");
        }
    }
}

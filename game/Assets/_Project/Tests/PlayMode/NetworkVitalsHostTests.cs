using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HexFall.Net;
using HexFall.Player;
using HexFall.Player.Locomotion;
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
using Object = UnityEngine.Object;

namespace HexFall.Net.Tests
{
    // Hit resolution and replicated vitals with a real in-process host: a second wizard is spawned on the server as
    // the victim (or the attacker), the host's own wizard is the other side. A second process (MPPM) is needed to see
    // another client's HUD; this proves the server decides and the replicated state follows.
    public class NetworkVitalsHostTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab";

        private GameObject _managerObject;
        private GameObject _cameraObject;
        private GameObject _prefab;
        private GameObject _floor;
        private readonly List<GameObject> _made = new List<GameObject>();
        private NetworkCombat _host;
        private SpellRegistry _registry;

        [TearDown]
        public void TearDown()
        {
            if (NetworkManager.Singleton != null) NetworkManager.Singleton.Shutdown();
            if (_managerObject != null) Object.DestroyImmediate(_managerObject);
            if (_cameraObject != null) Object.DestroyImmediate(_cameraObject);
            if (_floor != null) Object.DestroyImmediate(_floor);
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        // withFloor: the host stands on solid ground. Without it the host body falls through the empty test world
        // and a shot aimed at where it started misses it.
        private IEnumerator StartHost(int port, bool withFloor = false)
        {
#if UNITY_EDITOR
            _prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#endif
            Assert.IsNotNull(_prefab, "networked wizard prefab missing");
            if (withFloor)
            {
                _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _floor.transform.position = new Vector3(0f, -0.5f, 0f);
                _floor.transform.localScale = new Vector3(100f, 1f, 100f);
            }
            _cameraObject = new GameObject("TestCamera");
            _cameraObject.AddComponent<CinemachineCamera>();
            _managerObject = new GameObject("TestNetworkManager");
            var manager = _managerObject.AddComponent<NetworkManager>();
            var transport = _managerObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", (ushort)port);
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = _prefab };
            Assert.IsTrue(manager.StartHost());

            var player = manager.LocalClient?.PlayerObject;
            for (var i = 0; i < 60 && (player == null || player.GetComponent<NetworkCombat>().ServerCaster == null); i++)
            {
                yield return null;
                player = manager.LocalClient?.PlayerObject;
            }
            Assert.IsNotNull(player, "host player was not spawned");
            _host = player.GetComponent<NetworkCombat>();
            Assert.IsNotNull(_host.ServerCaster, "the server side of the combat did not start");
            _registry = _host.RegistryAsset.Build();
            yield return null;
        }

        // A second wizard owned by the server, parked where the test wants it with its own movement switched off so
        // nothing moves it. Its server combatant is configured before it spawns.
        private NetworkCombat SpawnWizard(Vector3 position, Action<CombatantSettings> configure = null)
        {
            var go = Object.Instantiate(_prefab);
            _made.Add(go);
            var combat = go.GetComponent<NetworkCombat>();
            if (configure != null)
            {
                var field = typeof(NetworkCombat).GetField("combatant", BindingFlags.NonPublic | BindingFlags.Instance);
                configure((CombatantSettings)field.GetValue(combat));
            }
            go.GetComponent<NetworkObject>().Spawn();
            Assert.IsNotNull(combat.Combatant, "the second wizard has a server combatant");
            go.GetComponent<PlayerMotor>().enabled = false;
            go.GetComponent<CharacterController>().enabled = false;
            go.transform.position = position;
            Physics.SyncTransforms();
            return combat;
        }

        // A wall child of the wizard standing for its hurtbox, so a bolt can strike it at a known place.
        private static void GiveHurtbox(NetworkCombat wizard, Vector3 centre, Vector3 forward)
        {
            var box = new GameObject("TestHurtbox");
            box.transform.SetParent(wizard.transform, true);
            box.transform.position = centre;
            box.transform.rotation = Quaternion.LookRotation(forward);
            box.AddComponent<BoxCollider>().size = new Vector3(6f, 6f, 0.2f);
            Physics.SyncTransforms();
        }

        private Vector3 HostMuzzle => _host.transform.position + Vector3.up * 1.3f;

        private Vector3 HostForward
        {
            get
            {
                var f = _host.transform.forward;
                f.y = 0f;
                return f.normalized;
            }
        }

        private CastRequestMsg HostRequest(ushort castId) => new CastRequestMsg
        {
            CastId = castId,
            Spell = _registry.BaseId.Value,
            Origin = HostMuzzle,
            Direction = PackedDirection.From(HostForward),
        };

        private static IEnumerator WaitFor(Func<bool> condition, float seconds = 3f)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator A_server_hit_lowers_the_targets_replicated_health_by_exactly_the_damage()
        {
            yield return StartHost(7801);
            var target = SpawnWizard(HostMuzzle + HostForward * 20f);
            GiveHurtbox(target, HostMuzzle + HostForward * 6f, HostForward);
            var vitals = target.GetComponent<NetworkVitals>();
            var shown = new List<(ParryGrade Grade, int Damage)>();
            vitals.HitShown += (grade, damage) => shown.Add((grade, damage));
            var hits = new List<ServerHit>();
            _host.HitDetected += hits.Add;
            Assert.AreEqual(100, vitals.State.Health);

            Assert.AreEqual(CastRejection.None, _host.ReceiveCast(HostRequest(1)));
            yield return WaitFor(() => hits.Count > 0 && shown.Count > 0);

            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(target.CombatId, hits[0].Record.Target);
            Assert.AreEqual(_registry.Base.Damage, hits[0].Record.Damage, "the record carries what the target took");
            Assert.AreEqual(100 - _registry.Base.Damage, target.Combatant.Health.Current, "applied once, on the server");
            Assert.AreEqual(100 - _registry.Base.Damage, vitals.State.Health, "the replicated value follows the server");
            Assert.IsTrue(vitals.State.Alive);
            Assert.AreEqual(1, shown.Count, "the clients are told once");
            Assert.AreEqual((ParryGrade.None, _registry.Base.Damage), shown[0]);
        }

        [UnityTest]
        public IEnumerator A_parried_hit_is_graded_and_absorbed_and_the_guard_replicates()
        {
            yield return StartHost(7802);
            var target = SpawnWizard(HostMuzzle + HostForward * 20f, s => { s.perfectParrySeconds = 5f; s.guardSeconds = 6f; });
            GiveHurtbox(target, HostMuzzle + HostForward * 6f, HostForward);
            var vitals = target.GetComponent<NetworkVitals>();
            var shown = new List<(ParryGrade Grade, int Damage)>();
            vitals.HitShown += (grade, damage) => shown.Add((grade, damage));
            var hits = new List<ServerHit>();
            _host.HitDetected += hits.Add;

            Assert.IsTrue(target.ReceiveParry(), "the parry request raises the server's shield");
            Assert.IsTrue(vitals.State.Guarding, "and the guard is replicated");
            Assert.AreEqual(2, vitals.State.ShieldCharges);

            Assert.AreEqual(CastRejection.None, _host.ReceiveCast(HostRequest(1)));
            yield return WaitFor(() => hits.Count > 0 && shown.Count > 0);

            Assert.AreEqual(ParryGrade.Perfect, hits[0].Record.Result);
            Assert.AreEqual(0, hits[0].Record.Damage);
            Assert.AreEqual(100, target.Combatant.Health.Current);
            Assert.AreEqual(100, vitals.State.Health);
            Assert.AreEqual((ParryGrade.Perfect, 0), shown[0], "the victim gets the grade for its parry feedback");
        }

        [UnityTest]
        public IEnumerator A_lethal_hit_kills_the_target_and_a_dead_player_can_neither_cast_nor_parry()
        {
            yield return StartHost(7803);
            var target = SpawnWizard(HostMuzzle + HostForward * 20f);
            GiveHurtbox(target, HostMuzzle + HostForward * 6f, HostForward);
            target.Combatant.Health.TakeDamage(90);
            var vitals = target.GetComponent<NetworkVitals>();
            var hits = new List<ServerHit>();
            _host.HitDetected += hits.Add;

            Assert.AreEqual(CastRejection.None, _host.ReceiveCast(HostRequest(1)));
            yield return WaitFor(() => hits.Count > 0);

            Assert.AreEqual(10, hits[0].Record.Damage, "only the health that was left");
            Assert.IsTrue(hits[0].Outcome.Eliminated);
            Assert.AreEqual(0, vitals.State.Health);
            Assert.IsFalse(vitals.State.Alive, "alive is replicated as false");
            Assert.IsFalse(target.GetComponent<PlayerInputReader>().enabled, "a dead owner stops reading input");

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("refused by the server"));
            var refused = new List<CastRejection>();
            target.CastRefused += (id, reason) => refused.Add(reason);
            var request = new CastRequestMsg
            {
                CastId = 1,
                Spell = _registry.BaseId.Value,
                Origin = target.transform.position + Vector3.up * 1.3f,
                Direction = PackedDirection.From(Vector3.forward),
            };
            Assert.AreEqual(CastRejection.Dead, target.ReceiveCast(request));
            Assert.IsFalse(target.ReceiveParry(), "no shield for the dead");
            Assert.AreEqual(0, target.ProjectilesInFlight);
        }

        [UnityTest]
        public IEnumerator The_owners_vitals_view_shows_the_replicated_health_and_takes_no_local_hits()
        {
            yield return StartHost(7804, withFloor: true);
            // The attacker is the second wizard, standing in front of the host's player and firing back at it.
            var attacker = SpawnWizard(_host.transform.position + HostForward * 10f);
            var direction = (_host.transform.position + Vector3.up - (attacker.transform.position + Vector3.up * 1.3f)).normalized;
            var vitals = _host.GetComponent<PlayerVitals>();
            Assert.IsTrue(vitals.UsesReplicatedState, "a spawned wizard's vitals are a view");
            var hits = new List<ServerHit>();
            attacker.HitDetected += hits.Add;

            var request = new CastRequestMsg
            {
                CastId = 1,
                Spell = _registry.BaseId.Value,
                Origin = attacker.transform.position + Vector3.up * 1.3f,
                Direction = PackedDirection.From(direction),
            };
            Assert.AreEqual(CastRejection.None, attacker.ReceiveCast(request));
            yield return WaitFor(() => hits.Count > 0);
            yield return WaitFor(() => vitals.ShownHealth < 100, 1f);

            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(_host.CombatId, hits[0].Record.Target);
            var expected = 100 - _registry.Base.Damage;
            Assert.AreEqual(expected, _host.Combatant.Health.Current);
            Assert.AreEqual(expected, vitals.ShownHealth, "the HUD status shows the replicated health, not a local calculation");

            vitals.TakeHit(new HitInfo(50, null, Vector3.zero, Vector3.up));
            Assert.AreEqual(expected, vitals.ShownHealth, "a client-side hit changes nothing");
        }
    }
}

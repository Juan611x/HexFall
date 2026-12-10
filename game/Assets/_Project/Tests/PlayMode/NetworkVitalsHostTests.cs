using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HexFall.Net;
using HexFall.Player;
using HexFall.Player.Locomotion;
using HexFall.Player.Server;
using HexFall.Player.Spells;
using HexFall.UI;
using NUnit.Framework;
using Unity.Cinemachine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.InputSystem;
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
            transport.SetConnectionData("127.0.0.1", TestPorts.For(port));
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
        private NetworkCombat SpawnWizard(Vector3 position, Action<CombatantSettings> configure = null, ulong? owner = null)
        {
            var go = Object.Instantiate(_prefab);
            _made.Add(go);
            var combat = go.GetComponent<NetworkCombat>();
            if (configure != null)
            {
                var field = typeof(NetworkCombat).GetField("combatant", BindingFlags.NonPublic | BindingFlags.Instance);
                configure((CombatantSettings)field.GetValue(combat));
            }
            if (owner.HasValue) go.GetComponent<NetworkObject>().SpawnWithOwnership(owner.Value);
            else go.GetComponent<NetworkObject>().Spawn();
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
        public IEnumerator The_owner_of_a_struck_wizard_gets_one_local_damage_signal_with_the_attackers_position()
        {
            yield return StartHost(7810, withFloor: true);
            // The struck wizard is the host's own player object, as in the real game; the attacker is a second wizard.
            var attacker = SpawnWizard(_host.transform.position + HostForward * 10f);
            var direction = (_host.transform.position + Vector3.up - (attacker.transform.position + Vector3.up * 1.3f)).normalized;
            var vitals = _host.GetComponent<NetworkVitals>();
            var shown = 0;
            vitals.HitShown += (grade, damage) => shown++;
            var received = new List<LocalDamage>();
            Action<LocalDamage> listener = received.Add;
            LocalDamageFeed.Received += listener;
            try
            {
                Assert.IsTrue(vitals.IsLocalPlayer, "the host's wizard is its local player object");

                Assert.AreEqual(CastRejection.None, attacker.ReceiveCast(new CastRequestMsg
                {
                    CastId = 1,
                    Spell = _registry.BaseId.Value,
                    Origin = attacker.transform.position + Vector3.up * 1.3f,
                    Direction = PackedDirection.From(direction),
                }));
                yield return WaitFor(() => shown > 0);
                yield return null;

                Assert.AreEqual(1, received.Count, "a host is server and client at once: still one signal per hit");
                Assert.AreEqual(_registry.Base.Damage, received[0].Taken);
                Assert.AreEqual(ParryGrade.None, received[0].Grade);
                Assert.AreEqual(100, received[0].MaxHealth);
                Assert.Less(Vector3.Distance(attacker.transform.position, received[0].Origin), 0.5f, "the attacker's position");
            }
            finally
            {
                LocalDamageFeed.Received -= listener;
            }
        }

        [UnityTest]
        public IEnumerator A_server_owned_wizard_that_is_not_the_local_player_gives_no_local_damage_signal()
        {
            yield return StartHost(7811);
            var target = SpawnWizard(HostMuzzle + HostForward * 20f);
            GiveHurtbox(target, HostMuzzle + HostForward * 6f, HostForward);
            var vitals = target.GetComponent<NetworkVitals>();
            var shown = 0;
            vitals.HitShown += (grade, damage) => shown++;
            var received = new List<LocalDamage>();
            Action<LocalDamage> listener = received.Add;
            LocalDamageFeed.Received += listener;
            try
            {
                Assert.IsTrue(vitals.IsOwner, "on the host the server-owned wizard reads as owned");
                Assert.IsFalse(vitals.IsLocalPlayer, "but it is not the host's player object");

                Assert.AreEqual(CastRejection.None, _host.ReceiveCast(HostRequest(1)));
                yield return WaitFor(() => shown > 0);
                yield return null;

                Assert.AreEqual(1, shown, "the hit itself still lands and is shown");
                Assert.AreEqual(0, received.Count, "only the local player's own hits are felt");
            }
            finally
            {
                LocalDamageFeed.Received -= listener;
            }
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
            // A dead owner is look-only: the reader stays on so the camera can orbit the body, but every other action is off.
            var input = target.GetComponent<PlayerInput>();
            Assert.IsTrue(input.enabled, "the look chain stays alive for the dead owner");
            foreach (var action in input.currentActionMap.actions)
                Assert.AreEqual(action.name == "Look", action.enabled, $"a dead owner keeps only the Look action ({action.name})");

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

        [UnityTest]
        public IEnumerator A_server_hit_on_a_second_wizard_plays_its_hit_shell_and_shows_the_damage_taken()
        {
            yield return StartHost(7861);
            var target = SpawnWizard(HostMuzzle + HostForward * 20f);
            GiveHurtbox(target, HostMuzzle + HostForward * 6f, HostForward);
            var shell = target.GetComponent<HitShell>();
            Assert.IsNotNull(shell, "the networked wizard carries a HitShell like the training dummy");
            var popups = new List<(Vector3 At, int Amount)>();
            Action<Vector3, int> collect = (at, amount) => popups.Add((at, amount));
            DamageFeed.Dealt += collect;
            try
            {
                Assert.AreEqual(CastRejection.None, _host.ReceiveCast(HostRequest(1)));
                yield return WaitFor(() => popups.Count > 0 && shell.LastSlot >= 0);
            }
            finally { DamageFeed.Dealt -= collect; }

            Assert.AreEqual(1, popups.Count, "one number per hit");
            Assert.AreEqual(_registry.Base.Damage, popups[0].Amount, "the number is the damage the target took");
            Assert.GreaterOrEqual(shell.LastSlot, 0, "the struck wizard plays its hit shell");
        }

        private static string HudHealth(GameObject hud) =>
            UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Label>(hud.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement, "player-health").text;

        [UnityTest]
        public IEnumerator The_hud_shows_the_owners_replicated_health_and_a_hit_on_another_wizard_does_not_touch_it()
        {
            GameObject hudPrefab = null;
#if UNITY_EDITOR
            hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/Hud.prefab");
#endif
            Assert.IsNotNull(hudPrefab, "Prefabs/UI/Hud.prefab");
            foreach (var other in Object.FindObjectsByType<PlayerHud>()) other.gameObject.SetActive(false);
            var hud = Object.Instantiate(hudPrefab);
            _made.Add(hud);
            yield return StartHost(7862, withFloor: true);
            var hostAt = _host.transform.position;

            // Another client's wizard: not owned by the host's client, so the server places it on the spawn ring.
            var remote = SpawnWizard(hostAt + Vector3.forward * 30f, owner: 99ul);
            Assert.IsFalse(remote.GetComponent<NetworkObject>().IsOwner, "the host is not the owner of the remote wizard");
            for (var i = 0; i < 5; i++) yield return null;
            var towardHost = hostAt - remote.transform.position;
            towardHost.y = 0f;
            Assert.Greater(towardHost.magnitude, 2f, "the remote wizard stands apart from the host");
            towardHost.Normalize();
            GiveHurtbox(remote, remote.transform.position + Vector3.up * 1.3f + towardHost * 2f, towardHost);

            // The attacker is a server-owned wizard beside the host. Like a remote copy on the host's screen, its own
            // vitals view stays off: only the host's wizard may drive the HUD.
            var side = Vector3.Cross(Vector3.up, towardHost).normalized;
            var attacker = SpawnWizard(hostAt + side * 10f);
            attacker.GetComponent<PlayerVitals>().enabled = false;
            var direction = (hostAt + Vector3.up - (attacker.transform.position + Vector3.up * 1.3f)).normalized;
            var hits = new List<ServerHit>();
            attacker.HitDetected += hits.Add;

            // The owner is hit: its HUD shows the server's number.
            var expected = 100 - _registry.Base.Damage;
            Assert.AreEqual(CastRejection.None, attacker.ReceiveCast(new CastRequestMsg
            {
                CastId = 1,
                Spell = _registry.BaseId.Value,
                Origin = attacker.transform.position + Vector3.up * 1.3f,
                Direction = PackedDirection.From(direction),
            }));
            yield return WaitFor(() => hits.Count > 0);
            yield return WaitFor(() => HudHealth(hud) == PlayerHudFormat.HealthLabel(expected, 100), 2f);
            Assert.AreEqual(_host.CombatId, hits[0].Record.Target, "the attacker hit the host's wizard");
            Assert.AreEqual(PlayerHudFormat.HealthLabel(expected, 100), HudHealth(hud), "the HUD shows the owner's replicated health");

            // The host hits the other wizard: the HUD must not follow that wizard's health.
            var remoteHits = new List<ServerHit>();
            _host.HitDetected += remoteHits.Add;
            var toRemote = HostRequest(2);
            toRemote.Direction = PackedDirection.From((remote.transform.position + Vector3.up * 1.3f - HostMuzzle).normalized);
            Assert.AreEqual(CastRejection.None, _host.ReceiveCast(toRemote));
            yield return WaitFor(() => remoteHits.Count > 0);
            yield return WaitFor(() => remote.Combatant.Health.Current < 100, 1f);
            yield return null;
            yield return null;

            Assert.AreEqual(remote.CombatId, remoteHits[0].Record.Target, "the host hit the other wizard");
            Assert.Less(remote.Combatant.Health.Current, 100, "the other wizard really was damaged");
            Assert.AreEqual(PlayerHudFormat.HealthLabel(expected, 100), HudHealth(hud), "damaging another wizard leaves the owner's HUD alone");
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using HexFall.Net;
using HexFall.Player;
using HexFall.Player.Locomotion;
using HexFall.Player.Server;
using HexFall.UI;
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
    // The waiting room with a real in-process host. A single host cannot get a second client to connect, so the
    // tests stand in for it by telling the match state how many players are connected (ServerEvaluate), which is
    // exactly what its per-tick count of the connected clients calls.
    public class NetworkMatchStateHostTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab";
        private const string HubPath = "Assets/_Project/Prefabs/Net/MatchHub.prefab";

        private GameObject _managerObject;
        private GameObject _cameraObject;
        private GameObject _floor;
        private GameObject _prefab;
        private GameObject _hubPrefab;
        private GameObject _hubObject;
        private readonly List<GameObject> _made = new List<GameObject>();
        private NetworkCombat _host;
        private NetworkMatchState _state;
        private SpellRegistry _registry;

        [TearDown]
        public void TearDown()
        {
            LocalPlayerName.Source = null;
            if (NetworkManager.Singleton != null) NetworkManager.Singleton.Shutdown();
            if (_hubObject != null) Object.DestroyImmediate(_hubObject);
            if (_managerObject != null) Object.DestroyImmediate(_managerObject);
            if (_cameraObject != null) Object.DestroyImmediate(_cameraObject);
            if (_floor != null) Object.DestroyImmediate(_floor);
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        private static T Load<T>(string path) where T : Object
        {
#if UNITY_EDITOR
            return AssetDatabase.LoadAssetAtPath<T>(path);
#else
            return null;
#endif
        }

        // `hostPlaysAlone` false stands in for a dedicated server (the real one never has a host).
        private IEnumerator StartHost(int port, bool hostPlaysAlone = false)
        {
            _prefab = Load<GameObject>(PrefabPath);
            Assert.IsNotNull(_prefab, "networked wizard prefab missing");
            _hubPrefab = Load<GameObject>(HubPath);
            Assert.IsNotNull(_hubPrefab, "match hub prefab missing");
            _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floor.transform.position = new Vector3(0f, -0.5f, 0f);
            _floor.transform.localScale = new Vector3(100f, 1f, 100f);
            _cameraObject = new GameObject("TestCamera");
            _cameraObject.AddComponent<CinemachineCamera>();
            _managerObject = new GameObject("TestNetworkManager");
            var manager = _managerObject.AddComponent<NetworkManager>();
            var transport = _managerObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", TestPorts.For(port));
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = _prefab };
            manager.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = _hubPrefab });
            Assert.IsTrue(manager.StartHost());

            var player = manager.LocalClient?.PlayerObject;
            for (var i = 0; i < 60 && (player == null || player.GetComponent<NetworkCombat>().ServerCaster == null); i++)
            {
                yield return null;
                player = manager.LocalClient?.PlayerObject;
            }
            Assert.IsNotNull(player, "host player was not spawned");
            _host = player.GetComponent<NetworkCombat>();
            _registry = _host.RegistryAsset.Build();

            // The scene-level hub, spawned the way an in-scene object is: after the host started.
            _hubObject = Object.Instantiate(_hubPrefab);
            _state = _hubObject.GetComponent<NetworkMatchState>();
            _state.HostPlaysAlone = hostPlaysAlone;
            _hubObject.GetComponent<NetworkObject>().Spawn();
            Assert.IsTrue(_state.IsSpawned, "the match hub did not spawn");
            yield return null;
        }

        private NetworkCombat SpawnWizard(Vector3 position)
        {
            var go = Object.Instantiate(_prefab);
            _made.Add(go);
            var combat = go.GetComponent<NetworkCombat>();
            go.GetComponent<NetworkObject>().Spawn();
            Assert.IsNotNull(combat.Combatant, "the second wizard has a server combatant");
            go.GetComponent<NetworkRespawn>().DelaySeconds = 60f;
            go.GetComponent<PlayerMotor>().enabled = false;
            go.GetComponent<CharacterController>().enabled = false;
            go.transform.position = position;
            Physics.SyncTransforms();
            return combat;
        }

        private CastRequestMsg HostRequest(ushort castId)
        {
            var forward = _host.transform.forward;
            forward.y = 0f;
            return new CastRequestMsg
            {
                CastId = castId,
                Spell = _registry.BaseId.Value,
                Origin = _host.transform.position + Vector3.up * 1.3f,
                Direction = PackedDirection.From(forward.normalized),
            };
        }

        private static IEnumerator WaitFor(Func<bool> condition, float seconds = 3f)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator A_host_alone_keeps_the_match_waiting()
        {
            yield return StartHost(7881);
            for (var i = 0; i < 10; i++) yield return null;

            Assert.AreEqual(MatchPhase.Waiting, _state.Phase);
            Assert.AreEqual(1, _state.Players, "the host is the one connected player");
            Assert.IsFalse(NetworkMatchState.PlayAllowed);
            Assert.AreSame(_state, NetworkMatchState.Current);
        }

        [UnityTest]
        public IEnumerator The_server_refuses_a_cast_while_waiting_and_accepts_it_once_the_match_runs()
        {
            yield return StartHost(7882);
            var refused = new List<CastRejection>();
            _host.CastRefused += (id, reason) => refused.Add(reason);

            Assert.AreEqual(CastRejection.MatchNotRunning, _host.ReceiveCast(HostRequest(1)));
            CollectionAssert.AreEqual(new[] { CastRejection.MatchNotRunning }, refused, "the refusal path tells the owner");
            Assert.AreEqual(0, _host.ProjectilesInFlight, "nothing was launched");

            _state.ServerEvaluate(2);
            Assert.AreEqual(CastRejection.None, _host.ReceiveCast(HostRequest(2)));
            Assert.AreEqual(1, _host.ProjectilesInFlight);
        }

        [UnityTest]
        public IEnumerator Parrying_and_charging_wait_for_the_match()
        {
            yield return StartHost(7883);

            Assert.IsFalse(_host.ReceiveParry(), "no parry while waiting");
            Assert.IsFalse(_host.ReceiveChargeStart(), "no charge while waiting");

            _state.ServerEvaluate(2);
            Assert.IsTrue(_host.ReceiveParry());
            Assert.IsTrue(_host.ReceiveChargeStart());
        }

        [UnityTest]
        public IEnumerator A_pickup_request_is_refused_while_waiting_and_judged_once_the_match_runs()
        {
            yield return StartHost(7884);
            var loadout = _host.GetComponent<NetworkLoadout>();
            var refusals = new List<PickupResult>();
            loadout.PickupRefused += (id, result) => refusals.Add(result);

            Assert.AreEqual(PickupResult.MatchNotRunning, loadout.ReceiveCollect(0));
            yield return WaitFor(() => refusals.Count > 0);
            CollectionAssert.AreEqual(new[] { PickupResult.MatchNotRunning }, refusals, "the owner is told like for any refusal");

            _state.ServerEvaluate(2);
            Assert.AreNotEqual(PickupResult.MatchNotRunning, loadout.ReceiveCollect(0), "the pickup rules decide from now on");
        }

        [UnityTest]
        public IEnumerator Starting_the_match_puts_every_score_back_to_zero()
        {
            yield return StartHost(7885);
            var other = SpawnWizard(_host.transform.position + Vector3.forward * 20f);
            var hostScore = _host.GetComponent<NetworkScore>();
            var otherScore = other.GetComponent<NetworkScore>();
            hostScore.RecordElimination(ScoreBoard.EnvironmentId, default);
            otherScore.RecordElimination(_host.CombatId, default);
            yield return WaitFor(() => hostScore.Kills == 1 && otherScore.Deaths == 1);
            Assert.AreEqual(1, hostScore.Deaths, "something to reset");
            Assert.AreEqual(1, hostScore.Kills);

            _state.ServerEvaluate(2);
            yield return WaitFor(() => hostScore.Kills == 0 && hostScore.Deaths == 0 && otherScore.Deaths == 0);

            Assert.AreEqual(0, hostScore.Kills);
            Assert.AreEqual(0, hostScore.Deaths);
            Assert.AreEqual(0, otherScore.Kills);
            Assert.AreEqual(0, otherScore.Deaths);
            Assert.AreEqual(0, NetworkScore.ServerBoard.KillsOf(_host.CombatId), "the server board is cleared too");
            Assert.AreEqual(0, NetworkScore.ServerBoard.DeathsOf(other.CombatId));
        }

        [UnityTest]
        public IEnumerator Starting_the_match_brings_every_player_back_with_full_health_on_its_own_slot()
        {
            yield return StartHost(7886);
            var other = SpawnWizard(_host.transform.position + Vector3.forward * 20f);
            _host.Combatant.Health.TakeDamage(40);
            other.Combatant.Health.TakeDamage(1000);
            Assert.IsFalse(other.Combatant.IsAlive, "one player is dead going in");
            var hostControl = _host.GetComponent<NetworkPlayerControl>();
            var otherControl = other.GetComponent<NetworkPlayerControl>();

            _state.ServerEvaluate(2);
            yield return null;

            Assert.IsTrue(_host.Combatant.Health.Current >= _host.Combatant.Health.Max, "full health for the one who was hurt");
            Assert.IsTrue(other.Combatant.IsAlive, "the dead player is back");
            Assert.IsTrue(other.Combatant.Health.Current >= other.Combatant.Health.Max);
            Assert.AreNotEqual(hostControl.Slot, otherControl.Slot, "two players do not start on one slot");

            var expected = hostControl.PositionOfSlot(hostControl.Slot);
            yield return WaitFor(() =>
            {
                var at = _host.GetComponent<PlayerMotor>().FeetPosition;
                return Vector2.Distance(new Vector2(expected.x, expected.z), new Vector2(at.x, at.z)) < 0.5f;
            });
            var feet = _host.GetComponent<PlayerMotor>().FeetPosition;
            Assert.Less(Vector2.Distance(new Vector2(expected.x, expected.z), new Vector2(feet.x, feet.z)), 0.5f, "the host stands on its slot");
        }

        [UnityTest]
        public IEnumerator A_running_match_keeps_running_when_players_leave_and_takes_late_joiners_without_restarting()
        {
            yield return StartHost(7887);
            var starts = 0;
            _state.Started += () => starts++;

            _state.ServerEvaluate(2);
            Assert.AreEqual(MatchPhase.Running, _state.Phase);
            _state.ServerEvaluate(1);
            Assert.AreEqual(MatchPhase.Running, _state.Phase, "a match with someone left goes on");
            _state.ServerEvaluate(3);
            Assert.AreEqual(MatchPhase.Running, _state.Phase);
            Assert.IsTrue(NetworkMatchState.PlayAllowed);
            Assert.AreEqual(1, starts, "a late joiner enters the match that runs; nothing restarts");
        }

        [UnityTest]
        public IEnumerator Without_a_hub_play_is_allowed()
        {
            yield return StartHost(7888);
            NetworkManager.Singleton.Shutdown();
            yield return null;
            Object.DestroyImmediate(_hubObject);
            _hubObject = null;

            Assert.IsNull(NetworkMatchState.Current);
            Assert.IsTrue(NetworkMatchState.PlayAllowed, "a game with no waiting room is not gated");
        }

        [UnityTest]
        public IEnumerator An_emptied_match_goes_back_to_waiting_and_the_next_group_starts_clean()
        {
            yield return StartHost(7889);
            var hostScore = _host.GetComponent<NetworkScore>();
            var starts = 0;
            _state.Started += () => starts++;

            _state.ServerEvaluate(2);
            hostScore.RecordElimination(ScoreBoard.EnvironmentId, default);
            yield return WaitFor(() => hostScore.Deaths == 1);
            Assert.AreEqual(1, hostScore.Deaths, "something to clear");

            _state.ServerEvaluate(0);
            Assert.AreEqual(MatchPhase.Waiting, _state.Phase, "nobody is left");
            Assert.IsFalse(NetworkMatchState.PlayAllowed, "play is gated again until the next group");

            _state.ServerEvaluate(2);
            Assert.AreEqual(MatchPhase.Running, _state.Phase);
            Assert.AreEqual(2, starts, "the next group starts a new match");
            yield return WaitFor(() => hostScore.Deaths == 0);
            Assert.AreEqual(0, hostScore.Deaths, "with the scores cleared");
        }

        [UnityTest]
        public IEnumerator A_host_started_in_the_sandbox_plays_alone()
        {
            yield return StartHost(7890, hostPlaysAlone: true);
            for (var i = 0; i < 5; i++) yield return null;

            Assert.AreEqual(MatchPhase.Running, _state.Phase, "a developer's host is not held in a waiting room");
            Assert.IsTrue(NetworkMatchState.PlayAllowed);
            Assert.AreEqual(CastRejection.None, _host.ReceiveCast(HostRequest(1)));
        }
    }
}

using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif
using Object = UnityEngine.Object;

namespace HexFall.Net.Tests
{
    // The match server's room against a real in-process host made from the shipped manager prefab. A host stands in
    // for the server (a second client cannot connect to it, see NetworkMatchLauncherTests): it is the one connected
    // client, the scene moves are the real Netcode ones, and the arena and waiting scenes are the real scenes of the
    // build, so what is exercised is the scene loading, the in-scene hub and the player spawn - not the number of
    // clients, which the pure rules cover.
    public class MatchCoordinatorTests
    {
        private const string ManagerPrefabPath = "Assets/_Project/Prefabs/Net/NetworkManager.prefab";

        // A host is one connected client, so the room never starts on its own here: each test says how many there are.
        private const int MinimumPlayers = 2;

        private GameObject _playerPrefab;
        private NetworkManager _manager;
        private MatchCoordinator _coordinator;

        // The tests move the process into the real arena and waiting scenes; the next test must find a clean one.
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (NetworkManager.Singleton != null)
            {
                var manager = NetworkManager.Singleton;
                manager.Shutdown();
                Object.DestroyImmediate(manager.gameObject);
            }

            var clean = SceneManager.CreateScene("CoordinatorTestClean" + System.Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(clean);
            for (var i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene != clean) yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        // The room the way the server bootstrap makes it: the manager has no player prefab of its own (the coordinator
        // spawns the players), and clients are synchronized additively.
        private void StartRoom(int port, string arena = MatchScenes.Arena)
        {
#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ManagerPrefabPath);
#else
            GameObject prefab = null;
#endif
            Assert.IsNotNull(prefab, "NetworkManager prefab missing");
            _manager = NetworkManagerProvider.Ensure(prefab);
            _playerPrefab = _manager.NetworkConfig.PlayerPrefab;
            Assert.IsNotNull(_playerPrefab, "the shipped manager has a player prefab to hand to the coordinator");
            _manager.NetworkConfig.PlayerPrefab = null;
            _manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", TestPorts.For(port));
            Assert.IsTrue(_manager.StartHost());
            _coordinator = MatchCoordinator.Attach(_manager, _playerPrefab, MinimumPlayers, arena, MatchScenes.Waiting);
        }

        private static IEnumerator WaitFor(System.Func<bool> condition, float seconds = 20f)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator A_room_with_too_few_players_stays_waiting_and_spawns_nobody()
        {
            StartRoom(7891);
            for (var i = 0; i < 10; i++) yield return null;
            _coordinator.Evaluate(1);
            yield return null;

            Assert.AreEqual(MatchRoomState.Waiting, _coordinator.State);
            Assert.AreEqual(LoadSceneMode.Additive, _manager.SceneManager.ClientSynchronizationMode, "a connecting client keeps its menu");
            Assert.IsNull(_manager.LocalClient.PlayerObject, "no player while the room waits");
            Assert.IsNull(NetworkMatchState.Current);
        }

        [UnityTest]
        public IEnumerator Enough_players_load_the_arena_for_everyone_and_spawn_the_players()
        {
            StartRoom(7892);
            _coordinator.Evaluate(2);
            yield return WaitFor(() => _coordinator.State == MatchRoomState.Running);

            Assert.AreEqual(MatchRoomState.Running, _coordinator.State);
            Assert.AreEqual(MatchScenes.Arena, SceneManager.GetActiveScene().name);
            Assert.AreEqual(LoadSceneMode.Single, _manager.SceneManager.ClientSynchronizationMode, "a late joiner goes straight into the arena");
            Assert.IsNotNull(NetworkManager.Singleton, "the manager survives the scene change");
            yield return WaitFor(() => _manager.LocalClient.PlayerObject != null);
            Assert.IsNotNull(_manager.LocalClient.PlayerObject, "the player is spawned once the arena is there");
            Assert.AreEqual(_manager.LocalClientId, _manager.LocalClient.PlayerObject.OwnerClientId);
            Assert.IsNotNull(NetworkMatchState.Current, "the arena's match hub is spawned");
            yield return WaitFor(() => NetworkMatchState.Current.Phase == MatchPhase.Running);
            Assert.AreEqual(MatchPhase.Running, NetworkMatchState.Current.Phase);
        }

        [UnityTest]
        public IEnumerator An_emptied_arena_returns_to_the_waiting_scene_and_the_next_group_starts_clean()
        {
            StartRoom(7893);
            _coordinator.Evaluate(2);
            yield return WaitFor(() => _coordinator.State == MatchRoomState.Running);
            yield return WaitFor(() => _manager.LocalClient.PlayerObject != null);
            Assert.AreEqual(MatchRoomState.Running, _coordinator.State);

            _coordinator.Evaluate(0);
            Assert.AreEqual(MatchRoomState.Closing, _coordinator.State);
            yield return WaitFor(() => _coordinator.State == MatchRoomState.Waiting);

            Assert.AreEqual(MatchRoomState.Waiting, _coordinator.State);
            Assert.AreEqual(MatchScenes.Waiting, SceneManager.GetActiveScene().name);
            Assert.AreEqual(LoadSceneMode.Additive, _manager.SceneManager.ClientSynchronizationMode);
            Assert.IsNull(NetworkMatchState.Current, "the arena's hub is gone with the arena");
            Assert.AreEqual(0, NetworkScore.Spawned.Count, "no scoreboard entry survives");
            Assert.IsNull(NetworkScore.ServerBoard);
        }

        [UnityTest]
        public IEnumerator A_client_that_connects_to_a_running_match_is_given_a_player()
        {
            StartRoom(7894);
            _coordinator.Evaluate(2);
            yield return WaitFor(() => _coordinator.State == MatchRoomState.Running);
            yield return WaitFor(() => _manager.LocalClient.PlayerObject != null);
            var player = _manager.LocalClient.PlayerObject;
            player.Despawn(true);
            yield return null;
            Assert.IsNull(_manager.LocalClient.PlayerObject, "the player is gone");

            _coordinator.OnClientConnected(_manager.LocalClientId);
            yield return WaitFor(() => _manager.LocalClient.PlayerObject != null);
            Assert.IsNotNull(_manager.LocalClient.PlayerObject);
            Assert.AreEqual(1, Object.FindObjectsByType<NetworkScore>().Length, "one player, not two");
        }

        [UnityTest]
        public IEnumerator A_client_that_connects_while_the_room_waits_gets_no_player()
        {
            StartRoom(7895);
            yield return null;

            _coordinator.OnClientConnected(_manager.LocalClientId);
            yield return null;
            Assert.IsNull(_manager.LocalClient.PlayerObject);
        }

        [UnityTest]
        public IEnumerator An_arena_that_cannot_load_leaves_the_room_waiting_and_says_so()
        {
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Could not start the match.*NoSuchArena"));
            LogAssert.ignoreFailingMessages = true;
            try
            {
                StartRoom(7896, "NoSuchArena");
                _coordinator.Evaluate(2);
                yield return null;
                yield return null;

                Assert.AreEqual(MatchRoomState.Waiting, _coordinator.State, "nothing moved; it will try again");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}

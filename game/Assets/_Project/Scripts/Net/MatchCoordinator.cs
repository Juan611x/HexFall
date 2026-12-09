using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HexFall.Net
{
    // The match server's room, made by DedicatedServerBootstrap on the server's NetworkManager object (which Netcode
    // keeps alive across scenes, so the room outlives the scenes it moves between). The server starts in an empty
    // waiting scene; clients that connect keep the scene they are in (their menu) until there are enough of them:
    //  - Waiting: clients are synchronized additively and decline the waiting scene (MatchConnection.ClientMayLoad),
    //    and no player is spawned.
    //  - Starting: with enough players connected the server loads the arena in single mode. Netcode sends that load to
    //    every client, which unloads its menu and loads the arena; the manager, being on a DontDestroyOnLoad object,
    //    survives on both sides.
    //  - Running: when the load completes the players are spawned (the arena's match hub, an in-scene object, has
    //    already started the match), and clients that connect later are brought straight into the arena - the
    //    synchronization mode is single from the moment the arena starts loading - and given their player.
    //  - Closing: when nobody is left the server loads the waiting scene (which destroys the arena's objects), clears
    //    the scoreboard and waits again, so the next group starts a clean match.
    // The decisions are MatchRoomRules'; this is the Netcode glue.
    public sealed class MatchCoordinator : MonoBehaviour
    {
        // How long to wait before trying a refused scene load again.
        private const float RetrySeconds = 1f;

        private NetworkManager _manager;
        private GameObject _playerPrefab;
        private int _minimumPlayers;
        private string _arenaScene;
        private string _waitingScene;
        private float _retryAt;

        public MatchRoomState State { get; private set; }

        // Call on a started server (or host); the scene manager exists from then on.
        public static MatchCoordinator Attach(NetworkManager manager, GameObject playerPrefab, int minimumPlayers, string arenaScene, string waitingScene)
        {
            var coordinator = manager.gameObject.AddComponent<MatchCoordinator>();
            coordinator._manager = manager;
            coordinator._playerPrefab = playerPrefab;
            coordinator._minimumPlayers = minimumPlayers;
            coordinator._arenaScene = arenaScene;
            coordinator._waitingScene = waitingScene;
            coordinator.Bind();
            return coordinator;
        }

        private void Bind()
        {
            _manager.SceneManager.SetClientSynchronizationMode(LoadSceneMode.Additive);
            _manager.SceneManager.OnLoadEventCompleted += OnLoadEventCompleted;
            _manager.OnClientConnectedCallback += OnClientConnected;
        }

        private void OnDestroy()
        {
            if (_manager == null) return;
            _manager.OnClientConnectedCallback -= OnClientConnected;
            if (_manager.SceneManager != null) _manager.SceneManager.OnLoadEventCompleted -= OnLoadEventCompleted;
        }

        private void Update()
        {
            if (_manager == null || !_manager.IsServer || !_manager.IsListening || _manager.SceneManager == null) return;
            Evaluate(_manager.ConnectedClientsIds.Count);
        }

        // Public so a test can stand in for the number of clients, which a single in-process host cannot vary.
        public void Evaluate(int connectedPlayers)
        {
            if (_manager == null || _manager.SceneManager == null || Time.unscaledTime < _retryAt) return;
            switch (MatchRoomRules.Next(State, connectedPlayers, _minimumPlayers))
            {
                case MatchRoomStep.StartMatch:
                    Move(MatchRoomState.Starting, _arenaScene);
                    break;
                case MatchRoomStep.ReturnToWaiting:
                    Move(MatchRoomState.Closing, _waitingScene);
                    break;
            }
        }

        // Loads `scene` for everyone in single mode, with clients synchronized the way the destination needs: a client
        // that connects while the arena is the server's scene goes into it, otherwise it keeps its menu.
        private void Move(MatchRoomState next, string scene)
        {
            var previous = State;
            State = next;
            _manager.SceneManager.SetClientSynchronizationMode(MatchRoomRules.ClientsJoinArena(next) ? LoadSceneMode.Single : LoadSceneMode.Additive);
            var status = _manager.SceneManager.LoadScene(scene, LoadSceneMode.Single);
            if (status == SceneEventProgressStatus.Started) return;

            State = previous;
            _manager.SceneManager.SetClientSynchronizationMode(MatchRoomRules.ClientsJoinArena(previous) ? LoadSceneMode.Single : LoadSceneMode.Additive);
            _retryAt = Time.unscaledTime + RetrySeconds;
            Debug.LogWarning($"[Server] Could not start the match: loading '{scene}' returned {status}; trying again.");
        }

        // Every client has the scene (or timed out). The arena: spawn the players of the clients that made it and drop
        // the ones that did not (a client that connected while the arena was loading never got it). The waiting scene:
        // the room is back to waiting.
        private void OnLoadEventCompleted(string sceneName, LoadSceneMode mode, List<ulong> clientsCompleted, List<ulong> clientsTimedOut)
        {
            if (sceneName == _arenaScene && State == MatchRoomState.Starting)
            {
                State = MatchRoomState.Running;
                var present = new List<ulong>(_manager.ConnectedClientsIds);
                foreach (var clientId in present)
                {
                    if (clientId == NetworkManager.ServerClientId || clientsCompleted.Contains(clientId)) SpawnPlayer(clientId);
                    else _manager.DisconnectClient(clientId, "The match was starting; try again.");
                }
            }
            else if (sceneName == _waitingScene && State == MatchRoomState.Closing)
            {
                State = MatchRoomState.Waiting;
                NetworkScore.ServerResetAll();
            }
        }

        // A client finished synchronizing. While the room waits it has nothing to spawn; in a running match it was
        // brought into the arena, so it gets its player.
        public void OnClientConnected(ulong clientId)
        {
            if (State == MatchRoomState.Running) SpawnPlayer(clientId);
        }

        private void SpawnPlayer(ulong clientId)
        {
            if (_playerPrefab == null || !_manager.ConnectedClients.TryGetValue(clientId, out var client) || client.PlayerObject != null) return;
            var player = Instantiate(_playerPrefab);
            player.GetComponent<NetworkObject>().SpawnAsPlayerObject(clientId, true);
        }
    }
}

using System;
using HexFall.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HexFall.Net
{
    // Rides on the client's NetworkManager object, which Netcode keeps alive across scenes, so it outlives the menu
    // that started the connection. It feeds the manager's events into a ConnectionAttempt and acts on the outcome:
    // a failed connection, or a server lost while the client waits in the lobby, reports back to the menu that is
    // still showing; a match lost once the arena began to load shuts the client down and brings the player back to
    // the menu with a notice. Leaving by choice takes the same way back, with no notice.
    public sealed class MatchConnection : MonoBehaviour
    {
        public const string MenuScene = MenuBootstrap.MenuScene;

        // On top of the server's own limit for the slowest client, for the spawn to arrive.
        private const float SpawnGraceSeconds = 10f;

        // Loads the menu scene. The client is shut down by then, so the arena is not worth fading out. Replaced by tests.
        public static Action<string> LoadMenu = SceneTransition.Cut;

        private ConnectionAttempt _attempt;
        private NetworkManager _manager;
        private PlayerSession _player;
        private Action<string> _failed;
        private bool _finished;

        public static MatchConnection Attach(NetworkManager manager, PlayerSession player, ConnectionAttempt attempt, Action<string> failed)
        {
            var connection = manager.gameObject.AddComponent<MatchConnection>();
            connection._manager = manager;
            connection._player = player;
            connection._attempt = attempt;
            connection._failed = failed;
            manager.OnClientDisconnectCallback += connection.OnDisconnected;
            manager.OnTransportFailure += connection.OnTransportFailure;
            return connection;
        }

        public bool IsFinished => _finished;

        // The scene rules of a client that waits in the lobby: the server's scene is an empty waiting scene the client
        // must not load (the menu stays), and the arena is taken only when the server moves everyone in (single mode).
        // An additive arena, which is what a client would get if it connected while the server is between scenes, is
        // declined as well so it never piles onto the menu. Netcode calls this for every scene the server asks for
        // (VerifySceneBeforeLoading).
        public static bool ClientMayLoad(int sceneIndex, string sceneName, LoadSceneMode mode) =>
            sceneName == MatchScenes.Arena && mode == LoadSceneMode.Single;

        // Hooks the manager's scene events once the client has started (the scene manager exists from then on).
        public void BindScenes()
        {
            var scenes = _manager.SceneManager;
            if (scenes == null) return;
            scenes.VerifySceneBeforeLoading = ClientMayLoad;
            scenes.OnLoad += OnSceneLoad;
        }

        // The client's own load of the arena marks the point of no return: from here the menu is leaving, so the
        // lobby can no longer cancel the connection (the load destroys it, which must not drop the player).
                public void OnSceneLoad(ulong clientId, string sceneName, LoadSceneMode mode, AsyncOperation operation)
        {
            if (_finished || clientId != _manager.LocalClientId || sceneName != MatchScenes.Arena) return;
            _attempt.OnArenaLoading();
            SceneTransition.Follow(sceneName, () => SceneTransition.ProgressOf(operation), HasWizard,
                _manager.NetworkConfig.LoadSceneTimeOut + SpawnGraceSeconds);
        }

        // The server spawns the wizards once every client has the arena, or has run out of time.
        private bool HasWizard() => _manager != null && _manager.LocalClient?.PlayerObject != null;

        // `StartClient` returned false: nothing was started.
        public void StartFailed()
        {
            _attempt.OnTransportFailure();
            Resolve();
        }

        // The player chose to leave the match. Nothing happens once the connection has ended.
        public void Leave()
        {
            if (!_finished) ReturnToMenu(null);
        }

        public void Cancel()
        {
            _attempt.Cancel();
            Resolve();
        }

        // Netcode raises this on the server for every client that leaves and on a client for itself only, with its own
        // id (NetworkConnectionManager maps the server's id to LocalClientId before invoking). The match only ends
        // when the local client is the one that left, so any other id is ignored.
        public void OnDisconnected(ulong clientId)
        {
            if (clientId != _manager.LocalClientId) return;
            _attempt.OnDisconnected(_manager.DisconnectReason);
        }

        private void OnTransportFailure() => _attempt.OnTransportFailure();

        private void Update()
        {
            if (_finished) return;
            // The server approved the connection: from here it brings this client into the arena.
            if (!_attempt.IsApproved && _manager.IsApproved) _attempt.OnApproved();
            _attempt.Tick(Time.unscaledDeltaTime);
            Resolve();
        }

        private void Resolve()
        {
            if (_finished) return;
            switch (_attempt.Outcome)
            {
                case ConnectionOutcome.ConnectFailed:
                {
                    var failed = _failed;
                    var message = _attempt.Message;
                    Finish();
                    failed?.Invoke(message);
                    break;
                }
                case ConnectionOutcome.Lost:
                    ReturnToMenu(_attempt.Message);
                    break;
                case ConnectionOutcome.Cancelled:
                    Finish();
                    break;
            }
        }

        // Finish marks the connection ended and unsubscribes before it shuts down, so nothing our own shutdown
        // raises can send the player back a second time.
        private void ReturnToMenu(string notice)
        {
            MenuReturn.Set(_player, notice);
            Finish();
            // The arena locks the cursor; the menu needs it.
            CursorRelease.ForMenu();
            LoadMenu(MenuScene);
        }

        // Stops the client and removes its manager; the next match starts from a fresh one.
        private void Finish()
        {
            _finished = true;
            LocalPlayerName.Source = null;
            if (_manager != null)
            {
                _manager.OnClientDisconnectCallback -= OnDisconnected;
                _manager.OnTransportFailure -= OnTransportFailure;
                if (_manager.SceneManager != null) _manager.SceneManager.OnLoad -= OnSceneLoad;
                _manager.Shutdown();
            }

            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject); // edit-mode tests
        }
    }
}

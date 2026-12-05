using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace HexFall.Net
{
    // DEV ONLY. A minimal on-screen panel to start the NetworkSandbox as Host, Client or dedicated Server.
    // It disappears once the network is running. Not part of the shipped game flow.
    public sealed class NetworkDevBootstrap : MonoBehaviour
    {
        [SerializeField] private string address = "127.0.0.1";
        [SerializeField] private ushort port = 7777;

        private string _error;

        // Only for a developer who opened the arena scene alone: never on the match server, and never for a client the
        // menu started (its manager carries a MatchConnection).
        public static bool ShouldShow(NetworkManager manager, bool serverMode) =>
            manager != null && !serverMode && !manager.TryGetComponent<MatchConnection>(out _);

        private void OnGUI()
        {
            var manager = NetworkManager.Singleton;
            if (!ShouldShow(manager, ProcessLaunch.Current.IsServer)) return;

            GUILayout.BeginArea(new Rect(10f, 10f, 260f, 220f));
            if (manager.IsListening)
            {
                GUILayout.Label(Status(manager));
                if (GUILayout.Button("Disconnect")) manager.Shutdown();
            }
            else
            {
                if (_error != null) GUILayout.Label(_error);
                address = GUILayout.TextField(address);
                if (GUILayout.Button("Host")) Launch(manager, manager.StartHost);
                if (GUILayout.Button("Client")) Launch(manager, manager.StartClient);
                if (GUILayout.Button("Server")) Launch(manager, manager.StartServer);
            }
            GUILayout.EndArea();
        }

        private void Launch(NetworkManager manager, System.Func<bool> start)
        {
            var transport = manager.GetComponent<UnityTransport>();
            if (transport == null)
            {
                Fail("NetworkManager has no UnityTransport.");
                return;
            }

            transport.UseWebSockets = true;
            transport.SetConnectionData(address, port);
            if (!start()) Fail($"Start failed ({address}:{port}).");
            else _error = null;
        }

        private void Fail(string message)
        {
            _error = message;
            Debug.LogError($"[NetworkDevBootstrap] {message}");
        }

        private static string Status(NetworkManager manager)
        {
            var mode = manager.IsHost ? "Host" : manager.IsServer ? "Server" : "Client";
            return $"{mode} (client id {manager.LocalClientId})";
        }
    }
}

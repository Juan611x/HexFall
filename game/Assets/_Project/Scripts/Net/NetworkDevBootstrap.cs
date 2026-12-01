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

        private void OnGUI()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null) return;

            GUILayout.BeginArea(new Rect(10f, 10f, 220f, 200f));
            if (manager.IsListening)
            {
                GUILayout.Label(Status(manager));
                if (GUILayout.Button("Disconnect")) manager.Shutdown();
            }
            else
            {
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
            transport.UseWebSockets = true;
            transport.SetConnectionData(address, port);
            start();
        }

        private static string Status(NetworkManager manager)
        {
            var mode = manager.IsHost ? "Host" : manager.IsServer ? "Server" : "Client";
            return $"{mode} (client id {manager.LocalClientId})";
        }
    }
}

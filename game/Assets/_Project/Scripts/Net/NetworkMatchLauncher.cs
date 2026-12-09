using System;
using HexFall.UI;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace HexFall.Net
{
    // The menu's IMatchLauncher: connects to the ticket's server as a client. Sit it on the object that holds
    // MenuBootstrap. The client stays on the lobby while the server waits for the match to fill (the server
    // synchronizes clients additively and the client declines its waiting scene); when the match starts Netcode's
    // scene management loads the arena over the menu. So this only has to start the client; MatchConnection (on the
    // client's NetworkManager) deals with the scene rules, failure and loss.
    public sealed class NetworkMatchLauncher : MonoBehaviour, IMatchLauncher
    {
        public const string BusyMessage = "Already connecting to a match.";
        public const string InvalidServerMessage = "The match server address is not valid.";
        public const string UnavailableMessage = "The networking layer is not set up in this build.";

        [SerializeField] private GameObject networkManagerPrefab;
        [SerializeField] private float connectTimeoutSeconds = 12f;

        private MatchConnection _connection;

        // For code that builds the launcher at runtime (and tests).
        public void Configure(GameObject prefab, float timeoutSeconds)
        {
            networkManagerPrefab = prefab;
            connectTimeoutSeconds = timeoutSeconds;
        }

        public void Launch(MatchTicket ticket, PlayerSession player, Action<string> failed)
        {
            if (_connection != null && !_connection.IsFinished)
            {
                failed(BusyMessage);
                return;
            }

            if (string.IsNullOrWhiteSpace(ticket.Address) || ticket.Port < 1 || ticket.Port > ushort.MaxValue)
            {
                failed(InvalidServerMessage);
                return;
            }

            var manager = NetworkManagerProvider.Ensure(networkManagerPrefab);
            var transport = manager != null ? manager.GetComponent<UnityTransport>() : null;
            if (transport == null)
            {
                failed(UnavailableMessage);
                return;
            }

            if (manager.IsListening)
            {
                failed(BusyMessage);
                return;
            }

            // The owner's wizard asks the server for this name when it spawns.
            LocalPlayerName.Source = () => player.Nickname;
            ApplyPlan(transport, ClientTransportPlan.For(ticket));
            _connection = MatchConnection.Attach(manager, player, new ConnectionAttempt(connectTimeoutSeconds), failed);
            if (manager.StartClient()) _connection.BindScenes();
            else _connection.StartFailed();
        }

        // SetConnectionData rebuilds the address data, so the path goes after it. Encryption is always set, so a
        // reused manager never keeps the secure setup of an earlier ticket.
        private static void ApplyPlan(UnityTransport transport, ClientTransportPlan plan)
        {
            transport.UseWebSockets = true;
            transport.SetConnectionData(plan.Address, plan.Port);
            transport.ConnectionData.WebSocketPath = plan.WebSocketPath;
            transport.UseEncryption = plan.UseEncryption;
            if (plan.UseEncryption) transport.SetClientSecrets(plan.ServerCommonName);
        }

        public void Cancel()
        {
            if (_connection != null && !_connection.IsFinished) _connection.Cancel();
        }
    }
}

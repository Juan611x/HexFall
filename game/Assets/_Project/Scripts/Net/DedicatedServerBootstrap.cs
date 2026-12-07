using System;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace HexFall.Net
{
    // Lives in the arena scene next to NetworkManagerSpawner and turns the process into the match server when the
    // launch options say so (see ProcessLaunch). Anywhere else - an editor play session, a client brought in from
    // the menu - it does nothing.
    [DefaultExecutionOrder(-900)]
    public sealed class DedicatedServerBootstrap : MonoBehaviour
    {
        // Exit code of a process that could not start listening, so a supervisor (a container restart policy) sees
        // the failure instead of an idle process.
        public const int StartFailedExitCode = 1;

        private ServerLaunchOptions _options;
        private Action<int> _quit = Application.Quit;

        // Tests inject options (instead of the real command line) and the way the process ends.
        public void Configure(ServerLaunchOptions options, Action<int> quit = null)
        {
            _options = options;
            _quit = quit ?? Application.Quit;
        }

        // Start, not Awake: the spawner makes the NetworkManager in its Awake, which has run for the whole scene by now.
        private void Start()
        {
            var options = _options ?? ProcessLaunch.Current;
            if (!options.IsServer) return;

            foreach (var warning in options.Warnings) Debug.LogWarning($"[Server] {warning}");

            var manager = NetworkManager.Singleton;
            if (manager == null)
            {
                Debug.LogError("[Server] There is no NetworkManager in the scene; cannot start the server.");
                return;
            }

            if (manager.IsListening) return;

            var transport = manager.GetComponent<UnityTransport>();
            if (transport == null)
            {
                Debug.LogError("[Server] The NetworkManager has no UnityTransport; cannot start the server.");
                return;
            }

            // A headless process has no vsync, so its loop would run flat out. The server only has work to do on
            // network ticks, so the loop is held to the tick rate.
            Application.targetFrameRate = (int)manager.NetworkConfig.TickRate;

            transport.UseWebSockets = true;
            // Forced: the transport would otherwise let its own -port/-ip arguments override these values.
            transport.SetConnectionData(true, options.ListenAddress, options.Port, options.ListenAddress);

            if (manager.StartServer())
                Debug.Log($"[Server] Listening on {options.ListenAddress}:{options.Port} (WebSockets)");
            else
            {
                Debug.LogError($"[Server] Could not listen on {options.ListenAddress}:{options.Port}; is the port in use?");
                // A server that cannot listen would sit idle forever: end the process so its supervisor restarts it.
                _quit(StartFailedExitCode);
            }
        }
    }
}

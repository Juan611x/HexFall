using System.Collections;
using HexFall.UI;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif
using Object = UnityEngine.Object;

namespace HexFall.Net.Tests
{
    // The arena bootstrap that turns a process into the match server. The decision comes from launch options, which
    // the tests inject, so no real command line or batch mode is needed.
    public class DedicatedServerBootstrapTests
    {
        private const string ManagerPrefabPath = "Assets/_Project/Prefabs/Net/NetworkManager.prefab";

        private GameObject _prefab;
        private GameObject _bootstrapObject;
        private DedicatedServerBootstrap _bootstrap;
        private int _originalFrameRate;

        [SetUp]
        public void SetUp()
        {
#if UNITY_EDITOR
            _prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ManagerPrefabPath);
#endif
            Assert.IsNotNull(_prefab, "NetworkManager prefab missing");
            _originalFrameRate = Application.targetFrameRate;
            _quitCode = null;
            // Inactive until a test has injected its options: the component starts on the first frame after it is enabled.
            _bootstrapObject = new GameObject("TestServerBootstrap");
            _bootstrapObject.SetActive(false);
            _bootstrap = _bootstrapObject.AddComponent<DedicatedServerBootstrap>();
        }

        [TearDown]
        public void TearDown()
        {
            Application.targetFrameRate = _originalFrameRate;
            if (NetworkManager.Singleton != null)
            {
                var manager = NetworkManager.Singleton;
                manager.Shutdown();
                Object.DestroyImmediate(manager.gameObject);
            }

            if (_bootstrapObject != null) Object.DestroyImmediate(_bootstrapObject);
        }

        private static ServerLaunchOptions Options(params string[] args) => ServerLaunchOptions.Parse(args, false);

        private int? _quitCode;

        private void Launch(ServerLaunchOptions options)
        {
            _bootstrap.Configure(options, code => _quitCode = code);
            _bootstrapObject.SetActive(true);
        }

        [UnityTest]
        public IEnumerator A_server_launch_listens_on_all_interfaces_with_websockets()
        {
            var port = TestPorts.For(7870);
            var manager = NetworkManagerProvider.Ensure(_prefab);
            LogAssert.Expect(LogType.Log, $"[Server] Listening on 0.0.0.0:{port} (WebSockets)");
            Launch(Options("-server", "-port", port.ToString()));
            yield return null;

            Assert.IsTrue(manager.IsServer);
            Assert.IsTrue(manager.IsListening);
            Assert.IsFalse(manager.IsClient);
            var transport = manager.GetComponent<UnityTransport>();
            Assert.IsTrue(transport.UseWebSockets);
            Assert.AreEqual("0.0.0.0", transport.ConnectionData.ServerListenAddress);
            Assert.AreEqual(port, transport.ConnectionData.Port);
        }

        [UnityTest]
        public IEnumerator The_listen_address_option_is_used()
        {
            var port = TestPorts.For(7871);
            var manager = NetworkManagerProvider.Ensure(_prefab);
            LogAssert.Expect(LogType.Log, $"[Server] Listening on 127.0.0.1:{port} (WebSockets)");
            Launch(Options("-server", "-port", port.ToString(), "-listen", "127.0.0.1"));
            yield return null;

            Assert.IsTrue(manager.IsListening);
            Assert.AreEqual("127.0.0.1", manager.GetComponent<UnityTransport>().ConnectionData.ServerListenAddress);
        }

        [UnityTest]
        public IEnumerator Option_warnings_are_logged_and_the_server_still_starts()
        {
            var port = TestPorts.For(7872);
            var manager = NetworkManagerProvider.Ensure(_prefab);
            LogAssert.Expect(LogType.Warning, "[Server] -listen 'localhost' is not an IP address; using 0.0.0.0.");
            LogAssert.Expect(LogType.Log, $"[Server] Listening on 0.0.0.0:{port} (WebSockets)");
            Launch(Options("-server", "-port", port.ToString(), "-listen", "localhost"));
            yield return null;

            Assert.IsTrue(manager.IsListening);
        }

        [UnityTest]
        public IEnumerator The_server_accepts_websockets_on_the_requested_path()
        {
            var port = TestPorts.For(7890);
            var manager = NetworkManagerProvider.Ensure(_prefab);
            LogAssert.Expect(LogType.Log, $"[Server] Listening on 0.0.0.0:{port} (WebSockets)");
            Launch(Options("-server", "-port", port.ToString(), "-wsPath", "/match"));
            yield return null;

            Assert.IsTrue(manager.IsListening);
            Assert.AreEqual("/match", manager.GetComponent<UnityTransport>().ConnectionData.WebSocketPath);
        }

        [UnityTest]
        public IEnumerator Without_a_path_the_server_listens_on_the_root()
        {
            var port = TestPorts.For(7891);
            var manager = NetworkManagerProvider.Ensure(_prefab);
            // A leftover path on the manager must not survive: the launch has to put the root back.
            manager.GetComponent<UnityTransport>().ConnectionData.WebSocketPath = "/stale";
            LogAssert.Expect(LogType.Log, $"[Server] Listening on 0.0.0.0:{port} (WebSockets)");
            Launch(Options("-server", "-port", port.ToString()));
            yield return null;

            Assert.AreEqual("/", manager.GetComponent<UnityTransport>().ConnectionData.WebSocketPath);
        }

        // A real WebSocket handshake against the running server. A second NetworkManager cannot live in this process
        // (Netcode keeps one singleton), so the client is a plain .NET WebSocket: the server's transport answers the
        // HTTP upgrade for its exact path and 404 for any other (com.unity.transport WebSocket.cs).
        [UnityTest]
        public IEnumerator A_client_on_the_servers_path_completes_the_handshake()
        {
            var port = TestPorts.For(7892);
            NetworkManagerProvider.Ensure(_prefab);
            LogAssert.Expect(LogType.Log, $"[Server] Listening on 127.0.0.1:{port} (WebSockets)");
            Launch(Options("-server", "-port", port.ToString(), "-listen", "127.0.0.1", "-wsPath", "/match"));
            yield return null;

            var attempt = TryHandshake(port, "/match");
            yield return attempt;

            Assert.IsFalse(attempt.TimedOut, "the server answered before the timeout");
            Assert.IsNull(attempt.Error, "the handshake on the matching path succeeds");
            Assert.IsTrue(attempt.Opened);
        }

        [UnityTest]
        public IEnumerator A_client_on_another_path_is_refused()
        {
            var port = TestPorts.For(7893);
            NetworkManagerProvider.Ensure(_prefab);
            LogAssert.Expect(LogType.Log, $"[Server] Listening on 127.0.0.1:{port} (WebSockets)");
            Launch(Options("-server", "-port", port.ToString(), "-listen", "127.0.0.1", "-wsPath", "/match"));
            yield return null;

            // Mono's ClientWebSocket hides the HTTP status, so ask for the upgrade by hand and read the status line.
            var attempt = TryUpgradeRequest(port, "/other");
            yield return attempt;

            Assert.IsFalse(attempt.TimedOut, "the server answered instead of leaving the client waiting");
            Assert.IsFalse(attempt.Opened);
            Assert.AreEqual(404, attempt.HttpStatus, $"the upgrade is rejected with HTTP 404, not some other failure ({attempt.Error})");
        }

        private sealed class Handshake : CustomYieldInstruction
        {
            public bool Opened;
            public string Error;
            public bool TimedOut;
            public int HttpStatus; // status line of a raw upgrade request; 0 when there was no HTTP response
            public bool Done;
            public override bool keepWaiting => !Done;
        }

        private static Handshake TryUpgradeRequest(int port, string path)
        {
            var result = new Handshake();
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    using var client = new System.Net.Sockets.TcpClient { ReceiveTimeout = 5000, SendTimeout = 5000 };
                    client.Connect("127.0.0.1", port);
                    var stream = client.GetStream();
                    var request = $"GET {path} HTTP/1.1\r\nHost: 127.0.0.1:{port}\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n" +
                                  "Sec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\nSec-WebSocket-Version: 13\r\n\r\n";
                    var bytes = System.Text.Encoding.ASCII.GetBytes(request);
                    stream.Write(bytes, 0, bytes.Length);
                    var statusLine = ReadStatusLine(stream);
                    var parts = statusLine.Split(' ');
                    if (parts.Length >= 2 && int.TryParse(parts[1], out var status)) result.HttpStatus = status;
                    result.Opened = result.HttpStatus == 101;
                    result.Error = statusLine.Length > 0 ? statusLine : "the connection closed before a status line";
                }
                // Only a real socket timeout counts as one; a reset or abort is a different failure and must say so.
                // Mono on Linux reports an expired receive timeout as WouldBlock (EAGAIN) instead of TimedOut.
                catch (System.IO.IOException e) when (e.InnerException is System.Net.Sockets.SocketException
                                                      {
                                                          SocketErrorCode: System.Net.Sockets.SocketError.TimedOut
                                                                           or System.Net.Sockets.SocketError.WouldBlock
                                                      })
                {
                    result.TimedOut = true;
                    result.Error = "timeout";
                }
                catch (System.Exception e)
                {
                    result.Error = $"{e.GetType().Name}: {e.Message}";
                }
                finally
                {
                    result.Done = true;
                }
            });
            return result;
        }

        // Reads up to the first line break (or the end of the stream), so a response split across packets still
        // yields a whole status line.
        private static string ReadStatusLine(System.IO.Stream stream)
        {
            var line = new System.Text.StringBuilder();
            while (line.Length < 1024)
            {
                var next = stream.ReadByte();
                if (next < 0 || next == '\n') break;
                line.Append((char)next);
            }

            return line.ToString().Trim();
        }

        private static Handshake TryHandshake(int port, string path)
        {
            var result = new Handshake();
            var socket = new System.Net.WebSockets.ClientWebSocket();
            var timeout = new System.Threading.CancellationTokenSource(System.TimeSpan.FromSeconds(5));
            socket.ConnectAsync(new System.Uri($"ws://127.0.0.1:{port}{path}"), timeout.Token).ContinueWith(task =>
            {
                result.Opened = socket.State == System.Net.WebSockets.WebSocketState.Open;
                result.TimedOut = task.IsCanceled;
                result.Error = task.IsFaulted ? task.Exception.GetBaseException().Message : (task.IsCanceled ? "timeout" : null);
                socket.Dispose();
                timeout.Dispose();
                result.Done = true;
            });
            return result;
        }

        [UnityTest]
        public IEnumerator A_server_runs_at_the_network_tick_rate_so_a_headless_loop_does_not_spin()
        {
            var manager = NetworkManagerProvider.Ensure(_prefab);
            LogAssert.Expect(LogType.Log, $"[Server] Listening on 0.0.0.0:{TestPorts.For(7873)} (WebSockets)");
            Launch(Options("-server", "-port", TestPorts.For(7873).ToString()));
            yield return null;

            Assert.AreEqual((int)manager.NetworkConfig.TickRate, Application.targetFrameRate);
        }

        [UnityTest]
        public IEnumerator Without_server_mode_nothing_starts_and_the_frame_rate_is_untouched()
        {
            var manager = NetworkManagerProvider.Ensure(_prefab);
            Application.targetFrameRate = 144;
            Launch(Options("-port", "9000"));
            yield return null;

            Assert.IsFalse(manager.IsListening);
            Assert.IsFalse(manager.IsServer);
            Assert.AreEqual(144, Application.targetFrameRate);
        }

        [UnityTest]
        public IEnumerator A_server_launch_without_a_network_manager_reports_it()
        {
            LogAssert.Expect(LogType.Error, "[Server] There is no NetworkManager in the scene; cannot start the server.");
            Launch(Options("-server"));
            yield return null;

            Assert.IsNull(NetworkManager.Singleton);
        }

        [UnityTest]
        public IEnumerator A_server_that_cannot_listen_logs_it_and_quits_with_a_failure_code()
        {
            var port = TestPorts.For(7874);
            var blocker = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Any, port);
            blocker.Start();
            try
            {
                NetworkManagerProvider.Ensure(_prefab);
                LogAssert.Expect(LogType.Error, $"[Server] Could not listen on 0.0.0.0:{port}; is the port in use?");
                LogAssert.ignoreFailingMessages = true;
                Launch(Options("-server", "-port", port.ToString()));
                yield return null;

                Assert.AreEqual(DedicatedServerBootstrap.StartFailedExitCode, _quitCode);
                Assert.AreNotEqual(0, _quitCode);
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
                blocker.Stop();
            }
        }

        [UnityTest]
        public IEnumerator A_server_that_listens_does_not_quit()
        {
            var port = TestPorts.For(7875);
            NetworkManagerProvider.Ensure(_prefab);
            LogAssert.Expect(LogType.Log, $"[Server] Listening on 0.0.0.0:{port} (WebSockets)");
            Launch(Options("-server", "-port", port.ToString()));
            yield return null;

            Assert.IsNull(_quitCode);
        }

        [UnityTest]
        public IEnumerator A_server_waits_for_players_without_a_player_of_its_own_and_brings_clients_in_additively()
        {
            var port = TestPorts.For(7876);
            var manager = NetworkManagerProvider.Ensure(_prefab);
            var playerPrefab = manager.NetworkConfig.PlayerPrefab;
            Assert.IsNotNull(playerPrefab, "the shipped manager has a player prefab for the sandbox");
            LogAssert.Expect(LogType.Log, $"[Server] Listening on 0.0.0.0:{port} (WebSockets)");
            Launch(Options("-server", "-port", port.ToString()));
            yield return null;

            Assert.IsNull(manager.NetworkConfig.PlayerPrefab, "no player is spawned for a client that connects to a waiting room");
            var coordinator = manager.GetComponent<MatchCoordinator>();
            Assert.IsNotNull(coordinator, "the room that starts the match once enough players are connected");
            Assert.AreEqual(MatchRoomState.Waiting, coordinator.State);
            Assert.AreEqual(UnityEngine.SceneManagement.LoadSceneMode.Additive, manager.SceneManager.ClientSynchronizationMode,
                "a connecting client keeps its menu while the room waits");
        }

        [UnityTest]
        public IEnumerator Without_server_mode_the_manager_keeps_its_player_and_has_no_room()
        {
            var manager = NetworkManagerProvider.Ensure(_prefab);
            Launch(Options("-port", "9000"));
            yield return null;

            Assert.IsNotNull(manager.NetworkConfig.PlayerPrefab, "the dev sandbox spawns its host's player as before");
            Assert.IsNull(manager.GetComponent<MatchCoordinator>());
        }
    }
}
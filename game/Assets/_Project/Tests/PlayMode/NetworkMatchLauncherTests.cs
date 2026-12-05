using System;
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
    // The menu's launcher against a real NetworkManager made from the shipped prefab. A second endpoint cannot live
    // in this process (Netcode keeps one singleton manager, and the test host pattern uses it), so these cover what
    // the launcher decides on its own: how it configures the client, what it reports when the server cannot be
    // reached, cancelling, and what a lost match does. Two real processes are needed to watch a full connection.
    public class NetworkMatchLauncherTests
    {
        private const string ManagerPrefabPath = "Assets/_Project/Prefabs/Net/NetworkManager.prefab";

        private GameObject _prefab;
        private GameObject _launcherObject;
        private NetworkMatchLauncher _launcher;
        private Action<string> _originalLoadMenu;
        private string _loadedScene;
        private readonly PlayerSession _player = new PlayerSession("Ash_Mage", false);

        [SetUp]
        public void SetUp()
        {
#if UNITY_EDITOR
            _prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ManagerPrefabPath);
#endif
            Assert.IsNotNull(_prefab, "NetworkManager prefab missing");
            _launcherObject = new GameObject("TestLauncher");
            _launcher = _launcherObject.AddComponent<NetworkMatchLauncher>();
            _launcher.Configure(_prefab, 3f);
            _originalLoadMenu = MatchConnection.LoadMenu;
            _loadedScene = null;
            MatchConnection.LoadMenu = name => _loadedScene = name;
            MenuReturn.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            MatchConnection.LoadMenu = _originalLoadMenu;
            LocalPlayerName.Source = null;
            MenuReturn.Clear();
            if (NetworkManager.Singleton != null)
            {
                var manager = NetworkManager.Singleton;
                manager.Shutdown();
                Object.DestroyImmediate(manager.gameObject);
            }

            if (_launcherObject != null) Object.DestroyImmediate(_launcherObject);
        }

        private MatchTicket ClosedPort(int port) => new MatchTicket("127.0.0.1", TestPorts.For(port));

        [UnityTest]
        public IEnumerator Launch_points_the_client_at_the_ticket_and_names_the_player()
        {
            string failure = null;
            _launcher.Launch(ClosedPort(7860), _player, error => failure = error);
            yield return null;

            var manager = NetworkManager.Singleton;
            Assert.IsNotNull(manager);
            var transport = manager.GetComponent<UnityTransport>();
            Assert.IsTrue(transport.UseWebSockets);
            Assert.AreEqual("127.0.0.1", transport.ConnectionData.Address);
            Assert.AreEqual(TestPorts.For(7860), transport.ConnectionData.Port);
            Assert.IsTrue(manager.IsClient, "the client is starting");
            Assert.AreEqual("Ash_Mage", LocalPlayerName.Source());
            Assert.IsNull(failure);
        }

        [UnityTest]
        public IEnumerator A_server_that_cannot_be_reached_reports_failed_within_the_timeout()
        {
            string failure = null;
            var calls = 0;
            _launcher.Launch(ClosedPort(7861), _player, error => { failure = error; calls++; });
            var waited = 0f;
            while (calls == 0 && waited < 10f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.AreEqual(1, calls);
            Assert.IsFalse(string.IsNullOrEmpty(failure));
            yield return null;
            Assert.IsNull(NetworkManager.Singleton, "the manager of a failed attempt is removed");
            Assert.IsNull(LocalPlayerName.Source);
        }

        [UnityTest]
        public IEnumerator Cancel_stops_the_attempt_without_reporting_a_failure()
        {
            var calls = 0;
            _launcher.Launch(ClosedPort(7862), _player, error => calls++);
            yield return null;
            _launcher.Cancel();
            yield return null;
            yield return null;

            Assert.AreEqual(0, calls);
            Assert.IsNull(NetworkManager.Singleton);
            Assert.IsNull(LocalPlayerName.Source);
        }

        [UnityTest]
        public IEnumerator Cancel_without_a_launch_does_nothing()
        {
            _launcher.Cancel();
            yield return null;
            Assert.IsNull(NetworkManager.Singleton);
        }

        [UnityTest]
        public IEnumerator A_launch_while_another_is_under_way_is_refused()
        {
            _launcher.Launch(ClosedPort(7863), _player, error => { });
            yield return null;
            string failure = null;
            _launcher.Launch(ClosedPort(7863), _player, error => failure = error);
            Assert.AreEqual(NetworkMatchLauncher.BusyMessage, failure);
        }

        [UnityTest]
        public IEnumerator An_invalid_ticket_fails_before_a_manager_is_made()
        {
            var failures = new System.Collections.Generic.List<string>();
            _launcher.Launch(new MatchTicket("", 7777), _player, failures.Add);
            _launcher.Launch(new MatchTicket("127.0.0.1", 0), _player, failures.Add);
            _launcher.Launch(new MatchTicket("127.0.0.1", 70000), _player, failures.Add);
            yield return null;

            Assert.AreEqual(3, failures.Count);
            Assert.That(failures, Is.All.EqualTo(NetworkMatchLauncher.InvalidServerMessage));
            Assert.IsNull(NetworkManager.Singleton);
        }

        [UnityTest]
        public IEnumerator Without_a_manager_prefab_the_launch_reports_unavailable()
        {
            _launcher.Configure(null, 3f);
            string failure = null;
            _launcher.Launch(ClosedPort(7864), _player, error => failure = error);
            yield return null;
            Assert.AreEqual(NetworkMatchLauncher.UnavailableMessage, failure);
        }

        [UnityTest]
        public IEnumerator A_manager_that_already_exists_is_reused_not_duplicated()
        {
            var first = NetworkManagerProvider.Ensure(_prefab);
            var second = NetworkManagerProvider.Ensure(_prefab);
            yield return null;
            Assert.AreSame(first, second);
            Assert.AreEqual(1, Object.FindObjectsByType<NetworkManager>().Length);
        }

        [UnityTest]
        public IEnumerator A_match_lost_after_approval_returns_to_the_menu_with_the_session_and_a_notice()
        {
            var manager = NetworkManagerProvider.Ensure(_prefab);
            var attempt = new ConnectionAttempt(3f);
            var failed = 0;
            MatchConnection.Attach(manager, _player, attempt, error => failed++);
            attempt.OnApproved();
            attempt.OnDisconnected("");
            yield return null;
            yield return null;

            Assert.AreEqual(MatchConnection.MenuScene, _loadedScene);
            Assert.IsTrue(MenuReturn.TryTake(out var session, out var notice));
            Assert.AreSame(_player, session);
            Assert.AreEqual(ConnectionAttempt.LostMessage, notice);
            Assert.AreEqual(0, failed, "the menu is gone; nothing is reported to it");
            Assert.IsNull(NetworkManager.Singleton, "the manager of the lost match is removed");
        }

        [UnityTest]
        public IEnumerator A_failed_connection_does_not_load_the_menu_again()
        {
            var manager = NetworkManagerProvider.Ensure(_prefab);
            var attempt = new ConnectionAttempt(3f);
            string failure = null;
            MatchConnection.Attach(manager, _player, attempt, error => failure = error);
            attempt.OnTransportFailure();
            yield return null;

            Assert.AreEqual(ConnectionAttempt.UnreachableMessage, failure);
            Assert.IsNull(_loadedScene);
            Assert.IsFalse(MenuReturn.TryTake(out _, out _));
        }

        [UnityTest]
        public IEnumerator A_disconnect_of_another_client_does_not_end_the_local_match()
        {
            var manager = NetworkManagerProvider.Ensure(_prefab);
            var attempt = new ConnectionAttempt(3f);
            var connection = MatchConnection.Attach(manager, _player, attempt, error => { });
            attempt.OnApproved();
            connection.OnDisconnected(manager.LocalClientId + 5);
            yield return null;

            Assert.AreEqual(ConnectionOutcome.None, attempt.Outcome);
            Assert.IsNull(_loadedScene);
            Assert.IsNotNull(NetworkManager.Singleton, "the match goes on");
        }

        [UnityTest]
        public IEnumerator A_disconnect_of_the_local_client_ends_the_match()
        {
            var manager = NetworkManagerProvider.Ensure(_prefab);
            var attempt = new ConnectionAttempt(3f);
            var connection = MatchConnection.Attach(manager, _player, attempt, error => { });
            attempt.OnApproved();
            connection.OnDisconnected(manager.LocalClientId);
            yield return null;

            Assert.AreEqual(ConnectionOutcome.Lost, attempt.Outcome);
            Assert.AreEqual(MatchConnection.MenuScene, _loadedScene);
        }
    }
}

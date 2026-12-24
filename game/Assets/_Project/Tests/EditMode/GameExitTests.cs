using System;
using System.Collections.Generic;
using System.Reflection;
using HexFall.Net;
using HexFall.Tutorial.Runtime;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // Leaving a match or the tutorial for the lobby by choice.
    public class GameExitTests
    {
        private readonly List<string> _loads = new List<string>();
        private readonly List<GameObject> _made = new List<GameObject>();
        private Action<string> _originalLoadMenu;
        private Action _originalFree;
        private int _frees;
        // What happened on the way out, in order: unblocking locks the cursor again, so it must come first.
        private readonly List<string> _wayOut = new List<string>();

        [SetUp]
        public void SetUp()
        {
            MenuReturn.Clear();
            _loads.Clear();
            _frees = 0;
            _originalLoadMenu = MatchConnection.LoadMenu;
            MatchConnection.LoadMenu = _loads.Add;
            _originalFree = CursorRelease.Free;
            CursorRelease.Free = () =>
            {
                _frees++;
                _wayOut.Add("free cursor");
            };
            LocalInputGate.Reset();
            _wayOut.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            MatchConnection.LoadMenu = _originalLoadMenu;
            CursorRelease.Free = _originalFree;
            LocalPlayerName.Source = null;
            LocalInputGate.Reset();
            MenuReturn.Clear();
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        private GameObject Make(string name)
        {
            var go = new GameObject(name);
            _made.Add(go);
            return go;
        }

        // A client already in the arena.
        private MatchConnection InMatch(PlayerSession player, out ConnectionAttempt attempt)
        {
            var manager = Make("Manager").AddComponent<NetworkManager>();
            attempt = new ConnectionAttempt(3f);
            attempt.OnArenaLoading();
            return MatchConnection.Attach(manager, player, attempt, error => Assert.Fail("reported " + error));
        }

        private static void Frame(MatchConnection connection) =>
            typeof(MatchConnection).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(connection, null);

        private static void AssertReturning(PlayerSession player)
        {
            Assert.IsTrue(MenuReturn.TryTake(out var session, out var notice));
            Assert.AreSame(player, session);
            Assert.IsNull(notice);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Leaving_a_match_returns_to_the_menu_with_the_session_and_no_notice(bool guest)
        {
            var player = new PlayerSession("Ash_Mage", guest);
            var connection = InMatch(player, out _);
            var manager = _made[0];

            connection.Leave();

            CollectionAssert.AreEqual(new[] { MenuBootstrap.MenuScene }, _loads);
            Assert.AreEqual(1, _frees);
            Assert.IsTrue(connection == null && manager == null, "the client is shut down and removed");
            AssertReturning(player);
        }

        [Test]
        public void Leaving_twice_or_hearing_of_our_own_shutdown_does_nothing_more()
        {
            var player = new PlayerSession("Ash_Mage", true);
            var connection = InMatch(player, out var attempt);

            connection.Leave();
            connection.Leave();
            attempt.OnTransportFailure();
            Frame(connection);

            Assert.AreEqual(1, _loads.Count);
            Assert.AreEqual(1, _frees);
            AssertReturning(player);
        }

        [Test]
        public void Leaving_after_the_connection_was_lost_does_nothing()
        {
            var connection = InMatch(new PlayerSession("Ash_Mage", true), out var attempt);
            attempt.OnTransportFailure();
            Frame(connection);
            Assert.IsTrue(MenuReturn.TryTake(out _, out var notice));
            Assert.AreEqual(ConnectionAttempt.LostMessage, notice);

            connection.Leave();

            Assert.AreEqual(1, _loads.Count);
            Assert.IsFalse(MenuReturn.TryTake(out _, out _));
        }

        [Test]
        public void The_arena_exit_leaves_the_live_match_once()
        {
            var player = new PlayerSession("Ash_Mage", false);
            InMatch(player, out _);
            var exit = Make("Exit").AddComponent<MatchExit>();

            exit.ReturnToLobby();
            exit.ReturnToLobby();

            Assert.AreEqual(1, _loads.Count);
            AssertReturning(player);
        }

        [Test]
        public void The_arena_exit_without_a_match_just_loads_the_menu_once()
        {
            var exit = Make("Exit").AddComponent<MatchExit>();

            exit.ReturnToLobby();
            exit.ReturnToLobby();

            CollectionAssert.AreEqual(new[] { MenuBootstrap.MenuScene }, _loads);
            Assert.AreEqual(1, _frees);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void The_tutorial_exit_loads_the_menu_once_and_keeps_the_session_waiting(bool guest)
        {
            var player = new PlayerSession("Ash_Mage", guest);
            MenuReturn.Set(player, null);
            var exit = Make("Exit").AddComponent<TutorialExit>();
            var loads = new List<string>();
            exit.LoadMenu = loads.Add;

            exit.ReturnToLobby();
            exit.ReturnToLobby();

            CollectionAssert.AreEqual(new[] { MenuBootstrap.MenuScene }, loads);
            Assert.AreEqual(1, _frees);
            AssertReturning(player);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Opening_the_tutorial_hands_the_session_over_before_the_scene_loads(bool guest)
        {
            var player = new PlayerSession("Ash_Mage", guest);
            var loads = new List<string>();

            MenuBootstrap.OpenTutorial(player, scene =>
            {
                loads.Add(scene);
                AssertReturning(player);
            });

            CollectionAssert.AreEqual(new[] { MenuBootstrap.TutorialScene }, loads);
        }

        // A menu open on the way out: the gate is static, so nothing else would ever open it again.
        private void BlockAsAnOpenMenuDoes()
        {
            LocalInputGate.SetBlocked(true);
            LocalInputGate.BlockedChanged += blocked => _wayOut.Add(blocked ? "block" : "unblock");
        }

        private void AssertUnblockedBeforeTheCursorIsFreed()
        {
            Assert.IsFalse(LocalInputGate.Blocked);
            CollectionAssert.AreEqual(new[] { "unblock", "free cursor" }, _wayOut);
        }

        [Test]
        public void Leaving_a_match_with_a_menu_open_unblocks_the_input()
        {
            var connection = InMatch(new PlayerSession("Ash_Mage", true), out _);
            BlockAsAnOpenMenuDoes();

            connection.Leave();

            AssertUnblockedBeforeTheCursorIsFreed();
        }

        [Test]
        public void Losing_a_match_with_a_menu_open_unblocks_the_input()
        {
            var connection = InMatch(new PlayerSession("Ash_Mage", true), out var attempt);
            BlockAsAnOpenMenuDoes();

            attempt.OnTransportFailure();
            Frame(connection);

            AssertUnblockedBeforeTheCursorIsFreed();
        }

        [Test]
        public void The_arena_exit_without_a_match_unblocks_the_input()
        {
            var exit = Make("Exit").AddComponent<MatchExit>();
            BlockAsAnOpenMenuDoes();

            exit.ReturnToLobby();

            AssertUnblockedBeforeTheCursorIsFreed();
        }

        [Test]
        public void The_tutorial_exit_unblocks_the_input()
        {
            var exit = Make("Exit").AddComponent<TutorialExit>();
            exit.LoadMenu = _loads.Add;
            BlockAsAnOpenMenuDoes();

            exit.ReturnToLobby();

            AssertUnblockedBeforeTheCursorIsFreed();
        }

        [Test]
        public void A_return_left_over_from_an_earlier_play_session_is_dropped()
        {
            var method = typeof(MenuReturn).GetMethod(nameof(MenuReturn.Clear));
            var reset = method.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();

            Assert.IsNotNull(reset, "statics survive a play session when domain reload is off");
            Assert.AreEqual(RuntimeInitializeLoadType.SubsystemRegistration, reset.loadType);
        }
    }
}

using System.Collections.Generic;
using HexFall.Net;
using HexFall.Player.Locomotion;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // Every change of the hardware cursor goes through GameCursor, which remembers what the game wants.
    public class GameCursorTests
    {
        private readonly List<bool> _writes = new List<bool>();
        private GameObject _wizard;
        private bool _locked;

        [SetUp]
        public void SetUp()
        {
            LocalInputGate.Reset();
            GameCursor.Reset();
            GameCursor.Write = _writes.Add;
            GameCursor.ReadLocked = () => _locked;
            _writes.Clear();
            _locked = false;
        }

        [TearDown]
        public void TearDown()
        {
            if (_wizard != null) Object.DestroyImmediate(_wizard);
            LocalInputGate.Reset();
            GameCursor.Reset();
        }

        [Test]
        public void What_the_game_wants_and_what_the_screen_has_are_kept_apart()
        {
            GameCursor.Request(true);

            CollectionAssert.AreEqual(new[] { true }, _writes);
            Assert.IsTrue(GameCursor.Wanted);
            Assert.IsFalse(GameCursor.IsLocked, "a browser can refuse");

            _locked = true;
            GameCursor.Request(false);

            Assert.IsFalse(GameCursor.Wanted);
            Assert.IsTrue(GameCursor.IsLocked);
        }

        [Test]
        public void A_new_play_session_wants_no_lock()
        {
            GameCursor.Request(true);

            GameCursor.Reset();

            Assert.IsFalse(GameCursor.Wanted);
        }

        [Test]
        public void The_input_reader_asks_through_it()
        {
            _wizard = new GameObject("Wizard");
            var reader = _wizard.AddComponent<PlayerInputReader>();

            reader.ControlsCursor = false;
            reader.ControlsCursor = true;

            CollectionAssert.AreEqual(new[] { true }, _writes);
            Assert.IsTrue(GameCursor.Wanted);
        }

        [Test]
        public void A_wizard_losing_control_releases_through_it()
        {
            _wizard = new GameObject("Wizard");
            var control = _wizard.AddComponent<NetworkPlayerControl>();
            control.Apply(new PlayerControl(true, true, true));
            GameCursor.Request(true);

            control.Apply(new PlayerControl(false, false, false));

            Assert.IsFalse(GameCursor.Wanted);
            CollectionAssert.AreEqual(new[] { true, false }, _writes);
        }

        [Test]
        public void Leaving_for_the_menu_releases_through_it()
        {
            GameCursor.Request(true);

            CursorRelease.Free();

            Assert.IsFalse(GameCursor.Wanted);
            CollectionAssert.AreEqual(new[] { true, false }, _writes);
        }
    }
}

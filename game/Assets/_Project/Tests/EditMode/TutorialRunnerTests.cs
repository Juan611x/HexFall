using System.Text.RegularExpressions;
using HexFall.Player;
using HexFall.Tutorial.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HexFall.UI.Tests
{
    public class TutorialRunnerTests
    {
        private GameObject _player;

        [SetUp]
        public void SetUp() => _player = new GameObject("Player");

        [TearDown]
        public void TearDown()
        {
            if (_player != null) Object.DestroyImmediate(_player);
        }

        [Test]
        public void ThePlayersCombatIsTheLocalPlayer()
        {
            var combat = _player.AddComponent<PlayerCombat>();
            Assert.AreSame(combat, TutorialRunner.FindLocalCombat(_player));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void APlayerWithoutCombatIsReported()
        {
            LogAssert.Expect(LogType.Warning, new Regex("PlayerCombat"));
            Assert.IsNull(TutorialRunner.FindLocalCombat(_player));
        }

        [Test]
        public void NoPlayerReportsNothing()
        {
            Assert.IsNull(TutorialRunner.FindLocalCombat(null));
            LogAssert.NoUnexpectedReceived();
        }
    }
}

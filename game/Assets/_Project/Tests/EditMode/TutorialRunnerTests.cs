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

        [Test]
        public void ThePresenterGetsASnapshotOfTheEntriesSoLaterListEditsDoNotDesyncIt()
        {
            var live = new System.Collections.Generic.List<TutorialStepEntry>
            {
                new TutorialStepEntry { id = "a", signalId = "a" },
                new TutorialStepEntry { id = "b", signalId = "b" },
            };
            var snapshot = TutorialRunner.Snapshot(live);

            live.RemoveAt(0);
            live.Add(new TutorialStepEntry { id = "c" });

            Assert.AreEqual(2, snapshot.Count);
            Assert.AreEqual("a", snapshot[0].id);
            Assert.AreEqual("b", snapshot[1].id);
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using HexFall.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HexFall.UI.Tests
{
    // The reassign logic on throwaway wizards, so no scene is touched.
    public class WizardColorLineupDemoTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _created) Object.DestroyImmediate(go);
            _created.Clear();
        }

        private WizardSuit NewSuit(string name)
        {
            var go = new GameObject(name);
            _created.Add(go);
            return go.AddComponent<WizardSuit>();
        }

        private WizardColorLineupDemo NewDemo(params WizardSuit[] wizards)
        {
            var go = new GameObject("Demo");
            _created.Add(go);
            var demo = go.AddComponent<WizardColorLineupDemo>();
            demo.SetWizards(wizards);
            return demo;
        }

        [Test]
        public void ReassignIsQuiet()
        {
            var demo = NewDemo(NewSuit("A"), NewSuit("B"));
            var logs = 0;
            Application.LogCallback count = (_, __, ___) => logs++;
            Application.logMessageReceived += count;
            try { demo.Reassign(new System.Random(1)); }
            finally { Application.logMessageReceived -= count; }
            Assert.AreEqual(0, logs, "Reassign must not log; the key handler does");
        }

        [Test]
        public void NullEntriesAreSkippedAndTheRestGetDistinctColors()
        {
            var a = NewSuit("A");
            var b = NewSuit("B");
            var demo = NewDemo(a, null, b);
            var colors = demo.Reassign(new System.Random(3));
            Assert.AreEqual(2, colors.Length);
            Assert.AreNotEqual(colors[0], colors[1]);
            Assert.AreEqual(colors[0], a.Color);
            Assert.AreEqual(colors[1], b.Color);
        }

        [Test]
        public void MoreThanSixWizardsOnlyColorTheFirstSixAndWarnOnce()
        {
            var suits = Enumerable.Range(0, 7).Select(i => NewSuit("W" + i)).ToArray();
            var seventhBefore = suits[6].Color;
            var demo = NewDemo(suits);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("7 wizards.*first 6"));
            var colors = demo.Reassign(new System.Random(5));
            Assert.AreEqual(6, colors.Length);
            Assert.AreEqual(6, colors.Distinct().Count());
            CollectionAssert.AreEqual(colors, suits.Take(6).Select(s => s.Color).ToArray());
            Assert.AreEqual(seventhBefore, suits[6].Color, "the extra wizard keeps its color");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void NoWizardsIsANoOp()
        {
            var demo = NewDemo();
            Assert.AreEqual(0, demo.Reassign(new System.Random(1)).Length);
        }
    }
}

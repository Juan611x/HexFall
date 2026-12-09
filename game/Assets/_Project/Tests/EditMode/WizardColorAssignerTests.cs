using System;
using System.Linq;
using HexFall.Player;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    public class WizardColorAssignerTests
    {
        private static WizardColorAssigner Assigner(int seed = 1) => new WizardColorAssigner(new System.Random(seed));

        [Test]
        public void ThereAreSixColors()
        {
            Assert.AreEqual(6, Enum.GetValues(typeof(WizardColor)).Length);
            Assert.AreEqual(6, WizardColorAssigner.MaxPlayers);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(3)]
        [TestCase(6)]
        public void AMatchGetsOneDistinctColorPerPlayer(int players)
        {
            var colors = Assigner().AssignMatch(players);
            Assert.AreEqual(players, colors.Length);
            Assert.AreEqual(players, colors.Distinct().Count());
        }

        [Test]
        public void TooManyPlayersAreRefused()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Assigner().AssignMatch(7));
        }

        [Test]
        public void ANegativePlayerCountIsRefused()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Assigner().AssignMatch(-1));
        }

        [Test]
        public void TheSameSeedGivesTheSameAssignment()
        {
            CollectionAssert.AreEqual(Assigner(42).AssignMatch(6), Assigner(42).AssignMatch(6));
        }

        [Test]
        public void DifferentSeedsEventuallyGiveDifferentOrders()
        {
            var first = Assigner(0).AssignMatch(6);
            var anyDifferent = Enumerable.Range(1, 20).Any(seed => !first.SequenceEqual(Assigner(seed).AssignMatch(6)));
            Assert.IsTrue(anyDifferent);
        }

        [Test]
        public void EveryColorCanBeDrawnFirst()
        {
            var firsts = Enumerable.Range(0, 200).Select(seed => Assigner(seed).AssignMatch(1)[0]).Distinct().Count();
            Assert.AreEqual(6, firsts);
        }

        [Test]
        public void AssignmentsNeverRepeatAcrossManySeeds()
        {
            for (var seed = 0; seed < 100; seed++)
                Assert.AreEqual(6, Assigner(seed).AssignMatch(6).Distinct().Count());
        }

        [Test]
        public void ALateJoinerGetsAColorNobodyHas()
        {
            var taken = new[] { WizardColor.Blue, WizardColor.Red };
            Assert.IsTrue(Assigner().TryAssignLateJoiner(taken, out var color));
            CollectionAssert.DoesNotContain(taken, color);
        }

        [Test]
        public void ALateJoinerGetsTheLastFreeColor()
        {
            var taken = Enum.GetValues(typeof(WizardColor)).Cast<WizardColor>().Where(c => c != WizardColor.Gray).ToArray();
            Assert.IsTrue(Assigner().TryAssignLateJoiner(taken, out var color));
            Assert.AreEqual(WizardColor.Gray, color);
        }

        [Test]
        public void ALateJoinerGetsNothingWhenEveryColorIsTaken()
        {
            var taken = Enum.GetValues(typeof(WizardColor)).Cast<WizardColor>().ToArray();
            Assert.IsFalse(Assigner().TryAssignLateJoiner(taken, out _));
        }

        [Test]
        public void ALateJoinerWithNothingTakenGetsAnyColor()
        {
            Assert.IsTrue(Assigner().TryAssignLateJoiner(Array.Empty<WizardColor>(), out _));
        }

        [Test]
        public void ARandomSourceIsRequired()
        {
            Assert.Throws<ArgumentNullException>(() => new WizardColorAssigner(null));
        }

        [Test]
        public void EveryColorHasADistinctOpaqueSuitColor()
        {
            var all = Enum.GetValues(typeof(WizardColor)).Cast<WizardColor>().ToArray();
            var suits = all.Select(WizardPalette.SuitColor).ToArray();
            Assert.AreEqual(6, suits.Distinct().Count());
            Assert.IsTrue(suits.All(c => Mathf.Approximately(c.a, 1f)));
        }

        [Test]
        public void GraySuitHasNoSaturationAndOthersDo()
        {
            Color.RGBToHSV(WizardPalette.SuitColor(WizardColor.Gray), out _, out var graySat, out _);
            Assert.Less(graySat, 0.1f);
            foreach (var c in new[] { WizardColor.Blue, WizardColor.Orange, WizardColor.Purple, WizardColor.Red, WizardColor.Yellow })
            {
                Color.RGBToHSV(WizardPalette.SuitColor(c), out _, out var sat, out _);
                Assert.Greater(sat, 0.5f, c.ToString());
            }
        }
    }
}

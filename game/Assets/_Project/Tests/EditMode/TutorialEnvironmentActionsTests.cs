using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using HexFall.Tutorial;
using HexFall.Tutorial.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The verbs a tutorial step can run: show/hide a group, damage the player, drain the shield.
    public class TutorialEnvironmentActionsTests
    {
        private GameObject _root;
        private GameObject _player;
        private PlayerCombat _combat;
        private PlayerVitals _vitals;
        private readonly List<string> _warnings = new List<string>();

        [SetUp]
        public void SetUp()
        {
            _warnings.Clear();
            _root = new GameObject("Root");
            _player = new GameObject("Player");
            _combat = _player.AddComponent<PlayerCombat>();
            Invoke(_combat, "Awake");
            _vitals = _player.AddComponent<PlayerVitals>();
            Invoke(_vitals, "Awake");
            Invoke(_vitals, "Start");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_player);
        }

        private TutorialGroup Group(string id, bool active)
        {
            var go = new GameObject("g_" + id);
            go.transform.SetParent(_root.transform);
            var group = go.AddComponent<TutorialGroup>();
            typeof(TutorialGroup).GetField("groupId", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(group, id);
            go.SetActive(active);
            return group;
        }

        private TutorialSequence Run(TutorialGroup[] groups, params string[] actions)
        {
            var sequence = new TutorialSequence(new[]
            {
                new TutorialStep("a", "a", new SignalCondition(new[] { "x" }, 1f), actions),
            });
            var dispatcher = new TutorialActionDispatcher(sequence, _warnings.Add);
            TutorialEnvironmentActions.Register(dispatcher, new TutorialGroupSet(groups), _vitals, _combat);
            sequence.Start();
            return sequence;
        }

        [Test]
        public void ShowAndHideActOnTheNamedGroup()
        {
            var shown = Group("a", false);
            var hidden = Group("b", true);
            Run(new[] { shown, hidden }, "show:a", "hide:b");
            Assert.IsTrue(shown.gameObject.activeSelf);
            Assert.IsFalse(hidden.gameObject.activeSelf);
            Assert.IsEmpty(_warnings);
        }

        [Test]
        public void AnUnknownGroupWarns()
        {
            Run(new TutorialGroup[0], "show:ghost");
            Assert.AreEqual(1, _warnings.Count);
            StringAssert.Contains("ghost", _warnings[0]);
        }

        [Test]
        public void DamagePlayerHurtsThePlayerWithoutKillingOrTouchingTheShield()
        {
            var shield = _combat.ShieldCharges;
            Run(new TutorialGroup[0], "damage_player:30");
            Assert.AreEqual(70, _vitals.Status.Health);
            Assert.AreEqual(shield, _combat.ShieldCharges);
            Run(new TutorialGroup[0], "damage_player:500");
            Assert.AreEqual(1, _vitals.Status.Health);
        }

        [Test]
        public void ABadDamageAmountWarnsAndDoesNothing()
        {
            Run(new TutorialGroup[0], "damage_player:lots", "damage_player");
            Assert.AreEqual(2, _warnings.Count);
            Assert.AreEqual(100, _vitals.Status.Health);
        }

        [Test]
        public void DrainShieldEmptiesTheShield()
        {
            Assume.That(_combat.ShieldCharges, Is.GreaterThan(0));
            Run(new TutorialGroup[0], "drain_shield");
            Assert.AreEqual(0, _combat.ShieldCharges);
        }

        private static void Invoke(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, null);
    }
}

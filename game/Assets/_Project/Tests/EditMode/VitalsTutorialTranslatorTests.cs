using System.Collections.Generic;
using HexFall.Player;
using HexFall.Player.Server;
using HexFall.Tutorial;
using HexFall.Tutorial.Translators;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    public class VitalsTutorialTranslatorTests
    {
        private sealed class RecordingSink : ITutorialSignalSink
        {
            public readonly List<TutorialSignal> Signals = new List<TutorialSignal>();

            public void Raise(TutorialSignal signal) => Signals.Add(signal);
        }

        private readonly List<Object> _made = new List<Object>();
        private readonly List<VitalsTutorialTranslator> _translators = new List<VitalsTutorialTranslator>();
        private GameObject _player;
        private RecordingSink _sink;

        [SetUp]
        public void SetUp()
        {
            _player = Track(new GameObject("Player"));
            _sink = new RecordingSink();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var t in _translators) t.Dispose();
            _translators.Clear();
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private T Track<T>(T o) where T : Object
        {
            _made.Add(o);
            return o;
        }

        private VitalsTutorialTranslator NewTranslator()
        {
            var t = new VitalsTutorialTranslator(_player, _sink);
            _translators.Add(t);
            return t;
        }

        private static void Damage(ParryGrade grade) =>
            LocalDamageFeed.Report(new LocalDamage(10, grade, Vector3.zero, 100));

        [Test]
        public void SignalIdsAreStable()
        {
            Assert.AreEqual("heal", VitalsTutorialTranslator.HealSignal);
            Assert.AreEqual("shield_refill", VitalsTutorialTranslator.ShieldRefillSignal);
            Assert.AreEqual("shield_block", VitalsTutorialTranslator.ShieldBlockSignal);
        }

        [Test]
        public void TheLocalPlayerCollectingAHealRaisesHeal()
        {
            NewTranslator();
            PickupFeed.Report(PickupKind.Heal, _player);
            Assert.AreEqual(1, _sink.Signals.Count);
            Assert.AreEqual("heal", _sink.Signals[0].Id);
        }

        [Test]
        public void AChildColliderOfTheLocalPlayerCounts()
        {
            var child = Track(new GameObject("Body"));
            child.transform.SetParent(_player.transform);
            NewTranslator();
            PickupFeed.Report(PickupKind.Heal, child);
            Assert.AreEqual("heal", _sink.Signals[0].Id);
        }

        [Test]
        public void AnotherCollectorRaisesNothing()
        {
            NewTranslator();
            PickupFeed.Report(PickupKind.Heal, Track(new GameObject("Other")));
            PickupFeed.Report(PickupKind.ShieldRefill, Track(new GameObject("Other2")));
            Assert.AreEqual(0, _sink.Signals.Count);
        }

        [Test]
        public void ANullCollectorRaisesNothing()
        {
            NewTranslator();
            PickupFeed.Report(PickupKind.Heal, null);
            Assert.AreEqual(0, _sink.Signals.Count);
        }

        [Test]
        public void TheLocalPlayerCollectingARefillRaisesShieldRefill()
        {
            NewTranslator();
            PickupFeed.Report(PickupKind.ShieldRefill, _player);
            Assert.AreEqual(1, _sink.Signals.Count);
            Assert.AreEqual("shield_refill", _sink.Signals[0].Id);
        }

        [Test]
        public void ASpellPickupRaisesNothing()
        {
            NewTranslator();
            PickupFeed.Report(PickupKind.Spell, _player);
            Assert.AreEqual(0, _sink.Signals.Count);
        }

        [TestCase(ParryGrade.Partial)]
        [TestCase(ParryGrade.Perfect)]
        public void AShieldedHitRaisesShieldBlock(ParryGrade grade)
        {
            NewTranslator();
            Damage(grade);
            Assert.AreEqual(1, _sink.Signals.Count);
            Assert.AreEqual("shield_block", _sink.Signals[0].Id);
        }

        [Test]
        public void AnUnshieldedHitRaisesNothing()
        {
            NewTranslator();
            Damage(ParryGrade.None);
            Assert.AreEqual(0, _sink.Signals.Count);
        }

        [Test]
        public void NothingIsRaisedAfterDispose()
        {
            var translator = NewTranslator();
            translator.Dispose();
            PickupFeed.Report(PickupKind.Heal, _player);
            PickupFeed.Report(PickupKind.ShieldRefill, _player);
            Damage(ParryGrade.Perfect);
            Assert.AreEqual(0, _sink.Signals.Count);
        }

        [Test]
        public void DisposingTwiceIsSafe()
        {
            var translator = NewTranslator();
            translator.Dispose();
            Assert.DoesNotThrow(translator.Dispose);
        }

        [Test]
        public void NullArgumentsThrow()
        {
            Assert.Throws<System.ArgumentNullException>(() => new VitalsTutorialTranslator(null, _sink));
            Assert.Throws<System.ArgumentNullException>(() => new VitalsTutorialTranslator(_player, null));
        }
    }
}

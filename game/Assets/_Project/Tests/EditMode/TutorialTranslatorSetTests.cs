using System;
using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using HexFall.Player.Locomotion;
using HexFall.Player.Server;
using HexFall.Player.Spells;
using HexFall.Tutorial;
using HexFall.Tutorial.Translators;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    public class TutorialTranslatorSetTests
    {
        private sealed class RecordingSink : ITutorialSignalSink
        {
            public readonly List<TutorialSignal> Signals = new List<TutorialSignal>();

            public void Raise(TutorialSignal signal) => Signals.Add(signal);
        }

        private sealed class FakeSource : IHeldSpellSource
        {
            public event Action<SpellDefinition> SpellChanged;

            public void Change(SpellDefinition spell) => SpellChanged?.Invoke(spell);
        }

        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private readonly List<TutorialTranslatorSet> _sets = new List<TutorialTranslatorSet>();
        private LocomotionMachine _machine;
        private GameObject _player;
        private FakeSource _source;
        private RecordingSink _sink;

        [SetUp]
        public void SetUp()
        {
            _machine = new LocomotionMachine(new LocomotionSettings(), LocomotionStateId.Grounded);
            _player = new GameObject("Player");
            _made.Add(_player);
            _source = new FakeSource();
            _sink = new RecordingSink();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var s in _sets) s.Dispose();
            _sets.Clear();
            foreach (var o in _made) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _made.Clear();
        }

        private TutorialTranslatorSet NewSet()
        {
            var set = new TutorialTranslatorSet(_machine, _player, _source, _sink);
            _sets.Add(set);
            return set;
        }

        private SpellDefinition Spell(string id)
        {
            var spell = ScriptableObject.CreateInstance<SpellDefinition>();
            typeof(SpellDefinition).GetField("id", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(spell, id);
            _made.Add(spell);
            return spell;
        }

        private void RaiseEveryFact()
        {
            var fire = Spell("fire");
            _source.Change(fire);
            DummyHitFeed.Report(new HitInfo(10, _player, Vector3.zero, Vector3.up, fire));
            PickupFeed.Report(PickupKind.Heal, _player);
            PickupFeed.Report(PickupKind.ShieldRefill, _player);
            LocalDamageFeed.Report(new LocalDamage(0, ParryGrade.Perfect, Vector3.zero, 100));
        }

        private List<string> Ids()
        {
            var ids = new List<string>();
            foreach (var s in _sink.Signals) ids.Add(s.Id);
            return ids;
        }

        [Test]
        public void EveryTranslatorReachesTheSink()
        {
            NewSet();
            RaiseEveryFact();
            CollectionAssert.AreEqual(
                new[] { "spell_pickup:fire", "dummy_hit:fire", "heal", "shield_refill", "shield_block" },
                Ids());
        }

        [Test]
        public void TickForwardsTheElapsedTimeToMove()
        {
            var set = NewSet();
            for (var i = 0; i < 100; i++)
                _machine.Tick(new PlayerIntent(Vector2.up, false, false, 0f), new GroundSense(true), 0.02f);
            _sink.Signals.Clear();
            set.Tick(0.5f);
            Assert.AreEqual(1, _sink.Signals.Count);
            Assert.AreEqual(LocomotionTutorialTranslator.MoveSignal, _sink.Signals[0].Id);
            Assert.Greater(_sink.Signals[0].Amount, 0f);
        }

        [Test]
        public void NothingIsRaisedAfterDispose()
        {
            var set = NewSet();
            set.Dispose();
            RaiseEveryFact();
            set.Tick(0.5f);
            Assert.IsEmpty(_sink.Signals);
        }

        [Test]
        public void DisposingTwiceIsSafe()
        {
            var set = NewSet();
            set.Dispose();
            Assert.DoesNotThrow(set.Dispose);
        }

        [Test]
        public void NullArgumentsThrow()
        {
            Assert.Throws<ArgumentNullException>(() => new TutorialTranslatorSet(null, _player, _source, _sink));
            Assert.Throws<ArgumentNullException>(() => new TutorialTranslatorSet(_machine, null, _source, _sink));
            Assert.Throws<ArgumentNullException>(() => new TutorialTranslatorSet(_machine, _player, null, _sink));
            Assert.Throws<ArgumentNullException>(() => new TutorialTranslatorSet(_machine, _player, _source, null));
        }

        [Test]
        public void AFailedConstructionLeavesNoSubscription()
        {
            Assert.Throws<ArgumentNullException>(() => new TutorialTranslatorSet(_machine, _player, null, _sink));
            RaiseEveryFact();
            Assert.IsEmpty(_sink.Signals);
        }
    }
}

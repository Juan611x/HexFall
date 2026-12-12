using System;
using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using HexFall.Player.Spells;
using HexFall.Tutorial;
using HexFall.Tutorial.Translators;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    public class SpellTutorialTranslatorTests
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

            public bool HasSubscribers => SpellChanged != null;
        }

        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private FakeSource _source;
        private RecordingSink _sink;

        [SetUp]
        public void SetUp()
        {
            _source = new FakeSource();
            _sink = new RecordingSink();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _made.Clear();
        }

        private SpellDefinition Spell(string id)
        {
            var spell = ScriptableObject.CreateInstance<SpellDefinition>();
            typeof(SpellDefinition).GetField("id", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(spell, id);
            _made.Add(spell);
            return spell;
        }

        [Test]
        public void PickupSignalIdBuildsThePrefixedId()
        {
            Assert.AreEqual("spell_pickup:water", SpellTutorialTranslator.PickupSignalId("water"));
            Assert.AreEqual("spell_pickup:", SpellTutorialTranslator.SpellPickupPrefix);
        }

        [Test]
        public void SwappingToFireRaisesItsPickupSignal()
        {
            using (new SpellTutorialTranslator(_source, _sink))
            {
                _source.Change(Spell("fire"));
            }
            Assert.AreEqual(1, _sink.Signals.Count);
            Assert.AreEqual("spell_pickup:fire", _sink.Signals[0].Id);
        }

        [Test]
        public void ANullSpellRaisesNothing()
        {
            using (new SpellTutorialTranslator(_source, _sink)) _source.Change(null);
            Assert.AreEqual(0, _sink.Signals.Count);
        }

        [TestCase(null)]
        [TestCase("")]
        public void ASpellWithoutAnIdRaisesNothing(string id)
        {
            using (new SpellTutorialTranslator(_source, _sink)) _source.Change(Spell(id));
            Assert.AreEqual(0, _sink.Signals.Count);
        }

        [Test]
        public void NothingIsRaisedAfterDispose()
        {
            var translator = new SpellTutorialTranslator(_source, _sink);
            translator.Dispose();
            _source.Change(Spell("fire"));
            Assert.AreEqual(0, _sink.Signals.Count);
            Assert.IsFalse(_source.HasSubscribers);
        }

        [Test]
        public void DisposingTwiceIsSafe()
        {
            var translator = new SpellTutorialTranslator(_source, _sink);
            translator.Dispose();
            Assert.DoesNotThrow(translator.Dispose);
        }

        [Test]
        public void ConstructorRejectsNulls()
        {
            Assert.Throws<ArgumentNullException>(() => new SpellTutorialTranslator(null, _sink));
            Assert.Throws<ArgumentNullException>(() => new SpellTutorialTranslator(_source, null));
        }

        [TestCase("Spell_Base", "base")]
        [TestCase("Spell_Fire", "fire")]
        [TestCase("Spell_Water", "water")]
        [TestCase("Spell_Earth", "earth")]
        public void TheShippedSpellAssetsCarryTheirStableId(string asset, string expected)
        {
            var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>($"Assets/_Project/Spells/{asset}.asset");
            Assert.IsNotNull(spell);
            Assert.AreEqual(expected, spell.Id);
        }

        [Test]
        public void PlayerCombatRaisesSpellChangedOnlyOnARealChange()
        {
            var go = new GameObject("Wizard");
            try
            {
                var combat = go.AddComponent<PlayerCombat>();
                typeof(PlayerCombat).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(combat, null);
                var seen = new List<SpellDefinition>();
                ((IHeldSpellSource)combat).SpellChanged += seen.Add;
                var fire = Spell("fire");
                var water = Spell("water");

                combat.SetSpell(fire);
                combat.SetSpell(fire);
                combat.SetSpell(water);

                CollectionAssert.AreEqual(new[] { fire, water }, seen);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}

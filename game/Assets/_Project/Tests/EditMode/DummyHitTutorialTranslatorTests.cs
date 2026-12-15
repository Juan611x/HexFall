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
    public class DummyHitTutorialTranslatorTests
    {
        private const string DummyPath = "Assets/_Project/Prefabs/Combat/TrainingDummy.prefab";

        private sealed class RecordingSink : ITutorialSignalSink
        {
            public readonly List<TutorialSignal> Signals = new List<TutorialSignal>();

            public void Raise(TutorialSignal signal) => Signals.Add(signal);
        }

        private readonly List<Object> _made = new List<Object>();
        private readonly List<DummyHitTutorialTranslator> _translators = new List<DummyHitTutorialTranslator>();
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

        private DummyHitTutorialTranslator NewTranslator()
        {
            var t = new DummyHitTutorialTranslator(_player, _sink);
            _translators.Add(t);
            return t;
        }

        private SpellDefinition Spell(string id)
        {
            var spell = Track(ScriptableObject.CreateInstance<SpellDefinition>());
            typeof(SpellDefinition).GetField("id", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(spell, id);
            return spell;
        }

        private static HitInfo Hit(GameObject source, SpellDefinition spell) =>
            new HitInfo(10, source, Vector3.zero, Vector3.up, spell);

        [Test]
        public void HitSignalIdBuildsThePrefixedId()
        {
            Assert.AreEqual("dummy_hit:earth", DummyHitTutorialTranslator.HitSignalId("earth"));
            Assert.AreEqual("dummy_hit:", DummyHitTutorialTranslator.DummyHitPrefix);
        }

        [Test]
        public void TheLocalPlayersFireHitRaisesItsSignal()
        {
            NewTranslator();
            DummyHitFeed.Report(Hit(_player, Spell("fire")));
            Assert.AreEqual(1, _sink.Signals.Count);
            Assert.AreEqual("dummy_hit:fire", _sink.Signals[0].Id);
        }

        [Test]
        public void AHitFromAChildOfTheLocalPlayerCounts()
        {
            var child = Track(new GameObject("Hand"));
            child.transform.SetParent(_player.transform);
            NewTranslator();
            DummyHitFeed.Report(Hit(child, Spell("water")));
            Assert.AreEqual("dummy_hit:water", _sink.Signals[0].Id);
        }

        [Test]
        public void AHitFromAnotherObjectRaisesNothing()
        {
            NewTranslator();
            DummyHitFeed.Report(Hit(Track(new GameObject("Other")), Spell("fire")));
            Assert.AreEqual(0, _sink.Signals.Count);
        }

        [Test]
        public void AHitWithoutASourceRaisesNothing()
        {
            NewTranslator();
            DummyHitFeed.Report(Hit(null, Spell("fire")));
            Assert.AreEqual(0, _sink.Signals.Count);
        }

        [Test]
        public void AHitWithoutASpellRaisesNothing()
        {
            NewTranslator();
            DummyHitFeed.Report(Hit(_player, null));
            Assert.AreEqual(0, _sink.Signals.Count);
        }

        [TestCase(null)]
        [TestCase("")]
        public void ASpellWithoutAnIdRaisesNothing(string id)
        {
            NewTranslator();
            DummyHitFeed.Report(Hit(_player, Spell(id)));
            Assert.AreEqual(0, _sink.Signals.Count);
        }

        [Test]
        public void NothingIsRaisedAfterDispose()
        {
            var translator = NewTranslator();
            translator.Dispose();
            DummyHitFeed.Report(Hit(_player, Spell("fire")));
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
            Assert.Throws<System.ArgumentNullException>(() => new DummyHitTutorialTranslator(null, _sink));
            Assert.Throws<System.ArgumentNullException>(() => new DummyHitTutorialTranslator(_player, null));
        }

        [Test]
        public void ATrainingDummyReportsTheHitItTakes()
        {
            var dummy = Track((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(DummyPath)));
            var component = dummy.GetComponent<TrainingDummy>();
            component.GetType().GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(component, null);
            var seen = new List<HitInfo>();
            void Handler(HitInfo h) => seen.Add(h);
            DummyHitFeed.Hit += Handler;
            try
            {
                var hit = Hit(_player, Spell("fire"));
                component.TakeHit(hit);
                component.TakeHit(new HitInfo(1000, _player, Vector3.zero, Vector3.up, hit.Spell));
                Assert.AreEqual(0, component.CurrentHealth, "the second hit must kill the dummy");
                component.TakeHit(hit); // already dead: ignored by the dummy, not reported
                Assert.AreEqual(2, seen.Count);
                Assert.AreSame(_player, seen[0].Source);
            }
            finally
            {
                DummyHitFeed.Hit -= Handler;
            }
        }

        [Test]
        public void AThrowingListenerDoesNotCancelTheHit()
        {
            var dummy = Track((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(DummyPath)));
            var component = dummy.GetComponent<TrainingDummy>();
            component.GetType().GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(component, null);
            void Handler(HitInfo h) => throw new System.InvalidOperationException("listener failure");
            DummyHitFeed.Hit += Handler;
            try
            {
                var before = component.CurrentHealth;
                Assert.Throws<System.InvalidOperationException>(() => component.TakeHit(Hit(_player, Spell("fire"))));
                Assert.Less(component.CurrentHealth, before);
            }
            finally
            {
                DummyHitFeed.Hit -= Handler;
            }
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // The water beam's jet: a looping water sound that runs exactly while the beam is out. It reuses the
    // projectile's looping-layer player (BoltFlightAudio); the beam starts it on Begin and stops it whenever it hides.
    public class WaterBeamSoundsTests
    {
        const string Clip = "Assets/ThirdParty/InternetArchive/SSELibraryWater/WaterJet.wav";
        const string WizardPath = "Assets/_Project/Prefabs/Characters/PlayerWizard.prefab";

        private readonly List<Object> _made = new List<Object>();
        private SpellBeam _beam;
        private BoltFlightAudio _jet;
        private SpellDefinition _spell;

        private T Track<T>(T o) where T : Object
        {
            _made.Add(o);
            return o;
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(target, value);

        [SetUp]
        public void SetUp()
        {
            var go = Track(new GameObject("Beam"));
            var pivot = Track(new GameObject("Pivot")).transform;
            pivot.SetParent(go.transform, false);
            pivot.gameObject.SetActive(false);
            _beam = go.AddComponent<SpellBeam>();
            Set(_beam, "pivot", pivot);
            _jet = go.AddComponent<BoltFlightAudio>();
            Set(_beam, "jetAudio", _jet);
            _spell = Track(ScriptableObject.CreateInstance<SpellDefinition>());
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        [Test]
        public void The_jet_runs_while_the_beam_is_out()
        {
            Assert.IsFalse(_jet.Active, "silent before the channel");
            _beam.Begin(_beam.gameObject, _spell);
            Assert.IsTrue(_jet.Active);
            _beam.End();
            Assert.IsFalse(_jet.Active, "silent once the channel ends");
        }

        [Test]
        public void The_jet_stops_when_the_beam_is_disabled_mid_channel()
        {
            _beam.Begin(_beam.gameObject, _spell);
            // Teardown path. EditMode does not send OnDisable to plain MonoBehaviours, so it is invoked directly,
            // as SpellBeamTests does.
            typeof(SpellBeam).GetMethod("OnDisable", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_beam, null);
            Assert.IsFalse(_jet.Active);
        }

        [Test]
        public void A_beam_without_a_jet_still_channels()
        {
            Set(_beam, "jetAudio", null);
            Assert.DoesNotThrow(() =>
            {
                _beam.Begin(_beam.gameObject, _spell);
                _beam.End();
            });
        }

        [Test]
        public void The_jet_clip_is_imported_for_looping_3D_use()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Clip);
            Assert.IsNotNull(clip, $"{Clip} not found.");
            Assert.That(clip.length, Is.InRange(11.9f, 12.1f));
            Assert.AreEqual(1, clip.channels);
            var importer = (AudioImporter)AssetImporter.GetAtPath(Clip);
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, importer.defaultSampleSettings.loadType, "PCM in memory keeps the loop point exact");
            Assert.IsTrue(importer.defaultSampleSettings.preloadAudioData, "no load hitch on the first channel");
            Assert.IsTrue(File.Exists("Assets/ThirdParty/InternetArchive/SSELibraryWater/LICENSE.txt"));
        }

        [TestCase("WaterHitTarget", 7.9f, 8.1f)]
        [TestCase("WaterHitSurface", 9.9f, 10.1f)]
        public void The_impact_loops_are_imported_for_looping_3D_use(string name, float min, float max)
        {
            var path = $"Assets/ThirdParty/InternetArchive/SSELibraryWater/{name}.wav";
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            Assert.IsNotNull(clip, $"{path} not found.");
            Assert.That(clip.length, Is.InRange(min, max));
            Assert.AreEqual(1, clip.channels);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, importer.defaultSampleSettings.loadType, "PCM in memory keeps the loop point exact");
            Assert.IsTrue(importer.defaultSampleSettings.preloadAudioData);
        }

        [Test]
        public void The_water_spell_loops_the_target_or_the_surface_impact()
        {
            var effects = AssetDatabase.LoadAssetAtPath<SpellDefinition>("Assets/_Project/Spells/Spell_Water.asset").Effects;
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/InternetArchive/SSELibraryWater/WaterHitTarget.wav"), effects.enemyHitClip);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/InternetArchive/SSELibraryWater/WaterHitSurface.wav"), effects.surfaceHitClip);
            Assert.That(effects.hitVolume, Is.GreaterThan(0f).And.AtMost(0.7f), "under the jet, never leading");
        }

        [Test]
        public void The_shipped_wizard_beam_has_its_impact_loop()
        {
            var beam = AssetDatabase.LoadAssetAtPath<GameObject>(WizardPath).GetComponentInChildren<SpellBeam>(true);
            var impact = new SerializedObject(beam).FindProperty("impactAudio").objectReferenceValue as BeamImpactAudio;
            Assert.IsNotNull(impact, "SpellBeam.impactAudio is not wired.");
            Assert.AreNotSame(beam.transform, impact.transform, "the impact moves to the beam end, so it needs its own object");
        }

        [Test]
        public void The_shipped_wizard_beam_plays_the_water_jet()
        {
            var wizard = AssetDatabase.LoadAssetAtPath<GameObject>(WizardPath);
            Assert.IsNotNull(wizard, $"{WizardPath} not found.");
            var beam = wizard.GetComponentInChildren<SpellBeam>(true);
            Assert.IsNotNull(beam, "PlayerWizard has no SpellBeam.");
            var jet = new SerializedObject(beam).FindProperty("jetAudio").objectReferenceValue as BoltFlightAudio;
            Assert.IsNotNull(jet, "SpellBeam.jetAudio is not wired.");
            var layers = new SerializedObject(jet).FindProperty("layers");
            var clips = Enumerable.Range(0, layers.arraySize)
                .Select(i => layers.GetArrayElementAtIndex(i).FindPropertyRelative("clip").objectReferenceValue).ToList();
            CollectionAssert.AreEqual(new Object[] { AssetDatabase.LoadAssetAtPath<AudioClip>(Clip) }, clips);
            var volume = layers.GetArrayElementAtIndex(0).FindPropertyRelative("volume").floatValue;
            Assert.That(volume, Is.AtLeast(0.4f).And.AtMost(0.7f), "audible like the fireball loops, never leading");
        }
    }
}

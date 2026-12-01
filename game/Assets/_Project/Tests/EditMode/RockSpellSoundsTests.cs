using System.IO;
using System.Linq;
using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The Earth spell's sounds as shipped: every rock whooshes once on launch with one of six swishes picked at
    // random (so the three rocks of a cast differ) and plays its own impact, a heavy thud on a target or the
    // stone crack and debris on any other surface.
    public class RockSpellSoundsTests
    {
        const string BoltPath = "Assets/_Project/Prefabs/Combat/Bolt_Rock.prefab";
        const string SpellPath = "Assets/_Project/Spells/Spell_Earth.asset";
        const string Rubberduck = "Assets/ThirdParty/OpenGameArt/RubberduckBreakingFallingHit";
        const string Weapons = "Assets/ThirdParty/InternetArchive/SSELibraryWeapons";

        static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, $"{path} not found.");
            return asset;
        }

        static void AssertShortMono(string path, float min, float max)
        {
            var clip = Load<AudioClip>(path);
            Assert.AreEqual(1, clip.channels, path);
            Assert.That(clip.length, Is.InRange(min, max), path);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.AreEqual(AudioClipLoadType.CompressedInMemory, importer.defaultSampleSettings.loadType, path);
            Assert.IsTrue(importer.defaultSampleSettings.preloadAudioData, $"{path}: no load hitch on the first rock");
        }

        [Test]
        public void The_rock_clips_are_imported_as_short_mono_sounds()
        {
            AssertShortMono($"{Rubberduck}/RockImpactSurface.wav", 1.0f, 1.2f);
            AssertShortMono($"{Rubberduck}/RockImpactTarget.wav", 0.3f, 0.5f);
            for (var i = 1; i <= 6; i++) AssertShortMono($"{Weapons}/RockSwish{i}.wav", 0.7f, 0.8f);
            Assert.IsTrue(File.Exists($"{Rubberduck}/LICENSE.txt"));
            Assert.IsTrue(File.Exists($"{Weapons}/LICENSE.txt"));
        }

        [Test]
        public void Each_rock_whooshes_once_with_one_of_the_six_swishes()
        {
            var audio = Load<GameObject>(BoltPath).GetComponent<BoltFlightAudio>();
            Assert.IsNotNull(audio, "Bolt_Rock has no BoltFlightAudio.");
            var layers = new SerializedObject(audio).FindProperty("layers");
            Assert.AreEqual(1, layers.arraySize, "one swish layer");
            var layer = layers.GetArrayElementAtIndex(0);
            Assert.IsTrue(layer.FindPropertyRelative("playOnce").boolValue, "the swish must not loop");
            var variants = layer.FindPropertyRelative("variants");
            var clips = Enumerable.Range(0, variants.arraySize)
                .Select(i => variants.GetArrayElementAtIndex(i).objectReferenceValue).ToList();
            CollectionAssert.AreEquivalent(
                Enumerable.Range(1, 6).Select(i => (Object)Load<AudioClip>($"{Weapons}/RockSwish{i}.wav")).ToList(), clips);
            Assert.That(layer.FindPropertyRelative("volume").floatValue, Is.AtLeast(0.3f).And.AtMost(0.6f),
                "three rocks swish at once: each stays lower than a single fireball loop");
        }

        [Test]
        public void The_earth_spell_picks_the_target_or_the_surface_impact()
        {
            var effects = Load<SpellDefinition>(SpellPath).Effects;
            Assert.AreEqual(Load<AudioClip>($"{Rubberduck}/RockImpactTarget.wav"), effects.enemyHitClip);
            Assert.AreEqual(Load<AudioClip>($"{Rubberduck}/RockImpactSurface.wav"), effects.surfaceHitClip);
            Assert.That(effects.hitVolume, Is.GreaterThan(0f).And.AtMost(0.7f));
        }
    }
}

using System.IO;
using System.Linq;
using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The base (air) spell's sounds as shipped: the orb flies with a looping magic wind and a quiet shimmer under
    // it, and bursts with a magic zap and sparkle on a surface or a heavier draining zap on a target.
    public class AirSpellSoundsTests
    {
        const string BoltPath = "Assets/_Project/Prefabs/Combat/Bolt_Air.prefab";
        const string SpellPath = "Assets/_Project/Spells/Spell_Base.asset";
        const string Magic = "Assets/ThirdParty/InternetArchive/SSELibraryMagic";

        static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, $"{path} not found.");
            return asset;
        }

        [TestCase("AirOrbWind", 11.9f, 12.1f, AudioClipLoadType.DecompressOnLoad)]
        [TestCase("AirOrbShimmer", 11.9f, 12.1f, AudioClipLoadType.DecompressOnLoad)]
        [TestCase("AirImpactSurface", 1.2f, 1.35f, AudioClipLoadType.CompressedInMemory)]
        [TestCase("AirImpactTarget", 0.65f, 0.75f, AudioClipLoadType.CompressedInMemory)]
        public void The_air_clips_are_imported_for_their_use(string name, float min, float max, AudioClipLoadType load)
        {
            var path = $"{Magic}/{name}.wav";
            var clip = Load<AudioClip>(path);
            Assert.AreEqual(1, clip.channels);
            Assert.That(clip.length, Is.InRange(min, max));
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.AreEqual(load, importer.defaultSampleSettings.loadType, "loops stay PCM for an exact loop point; short impacts stay compressed");
            Assert.IsTrue(importer.defaultSampleSettings.preloadAudioData);
            Assert.IsTrue(File.Exists($"{Magic}/LICENSE.txt"));
        }

        [Test]
        public void The_air_orb_flies_with_the_magic_wind_over_a_quieter_shimmer()
        {
            var audio = Load<GameObject>(BoltPath).GetComponent<BoltFlightAudio>();
            Assert.IsNotNull(audio, "Bolt_Air has no BoltFlightAudio.");
            var layers = new SerializedObject(audio).FindProperty("layers");
            var byClip = Enumerable.Range(0, layers.arraySize).Select(layers.GetArrayElementAtIndex)
                .ToDictionary(l => l.FindPropertyRelative("clip").objectReferenceValue, l => l);
            var wind = Load<AudioClip>($"{Magic}/AirOrbWind.wav");
            var shimmer = Load<AudioClip>($"{Magic}/AirOrbShimmer.wav");
            CollectionAssert.AreEquivalent(new Object[] { wind, shimmer }, byClip.Keys.ToList());
            foreach (var layer in byClip.Values) Assert.IsFalse(layer.FindPropertyRelative("playOnce").boolValue, "both loop in flight");
            var windVolume = byClip[wind].FindPropertyRelative("volume").floatValue;
            var shimmerVolume = byClip[shimmer].FindPropertyRelative("volume").floatValue;
            Assert.That(windVolume, Is.AtLeast(0.4f).And.AtMost(0.7f));
            Assert.That(shimmerVolume, Is.GreaterThan(0f).And.LessThan(windVolume), "the shimmer sits under the wind");
        }

        [Test]
        public void The_base_spell_picks_the_target_or_the_surface_impact()
        {
            var effects = Load<SpellDefinition>(SpellPath).Effects;
            Assert.AreEqual(Load<AudioClip>($"{Magic}/AirImpactTarget.wav"), effects.enemyHitClip);
            Assert.AreEqual(Load<AudioClip>($"{Magic}/AirImpactSurface.wav"), effects.surfaceHitClip);
            Assert.That(effects.hitVolume, Is.GreaterThan(0f).And.AtMost(0.7f));
        }
    }
}

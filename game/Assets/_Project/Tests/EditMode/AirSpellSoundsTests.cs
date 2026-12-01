using System.IO;
using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The base (air) spell's sounds as shipped (user picks 2026-11-30, rubberduck "80 CC0 RPG SFX"): the orb
    // whooshes once on launch, and bursts with one magic hit on a target and another on any other surface.
    public class AirSpellSoundsTests
    {
        const string BoltPath = "Assets/_Project/Prefabs/Combat/Bolt_Air.prefab";
        const string SpellPath = "Assets/_Project/Spells/Spell_Base.asset";
        const string Rpg = "Assets/ThirdParty/OpenGameArt/RubberduckRpgSfx";

        static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, $"{path} not found.");
            return asset;
        }

        [TestCase("AirOrbWhoosh", 0.95f, 1.05f)]
        [TestCase("AirImpactTarget", 0.5f, 0.6f)]
        [TestCase("AirImpactSurface", 0.8f, 0.9f)]
        public void The_air_clips_are_imported_as_short_mono_sounds(string name, float min, float max)
        {
            var path = $"{Rpg}/{name}.wav";
            var clip = Load<AudioClip>(path);
            Assert.AreEqual(1, clip.channels);
            Assert.That(clip.length, Is.InRange(min, max));
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.AreEqual(AudioClipLoadType.CompressedInMemory, importer.defaultSampleSettings.loadType);
            Assert.IsTrue(importer.defaultSampleSettings.preloadAudioData);
            Assert.IsTrue(File.Exists($"{Rpg}/LICENSE.txt"));
        }

        [Test]
        public void The_air_orb_whooshes_once_on_launch()
        {
            var audio = Load<GameObject>(BoltPath).GetComponent<BoltFlightAudio>();
            Assert.IsNotNull(audio, "Bolt_Air has no BoltFlightAudio.");
            var layers = new SerializedObject(audio).FindProperty("layers");
            Assert.AreEqual(1, layers.arraySize, "one whoosh layer");
            var layer = layers.GetArrayElementAtIndex(0);
            Assert.AreEqual(Load<AudioClip>($"{Rpg}/AirOrbWhoosh.wav"), layer.FindPropertyRelative("clip").objectReferenceValue);
            Assert.IsTrue(layer.FindPropertyRelative("playOnce").boolValue, "the whoosh fades by itself: looping it would pulse");
            Assert.AreEqual(0, layer.FindPropertyRelative("variants").arraySize);
            Assert.That(layer.FindPropertyRelative("volume").floatValue, Is.AtLeast(0.4f).And.AtMost(0.7f));
        }

        [Test]
        public void The_base_spell_picks_the_target_or_the_surface_impact()
        {
            var effects = Load<SpellDefinition>(SpellPath).Effects;
            Assert.AreEqual(Load<AudioClip>($"{Rpg}/AirImpactTarget.wav"), effects.enemyHitClip);
            Assert.AreEqual(Load<AudioClip>($"{Rpg}/AirImpactSurface.wav"), effects.surfaceHitClip);
            Assert.That(effects.hitVolume, Is.GreaterThan(0f).And.AtMost(0.7f));
        }
    }
}

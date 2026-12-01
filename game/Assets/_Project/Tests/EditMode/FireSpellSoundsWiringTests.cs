using System.Linq;
using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The Fire spell's sounds as shipped: the bolt carries the whoosh and the flame crackle while it flies,
    // the spell picks the target or the surface impact. Levels stay low so the sounds support the action.
    public class FireSpellSoundsWiringTests
    {
        const string BoltPath = "Assets/_Project/Prefabs/Combat/Bolt_Fire.prefab";
        const string SpellPath = "Assets/_Project/Spells/Spell_Fire.asset";
        const string Legit = "Assets/ThirdParty/OpenGameArt/LegitAudioFireStaff";
        const string Matthey = "Assets/ThirdParty/OpenGameArt/JulienMatthey";

        static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, $"{path} not found.");
            return asset;
        }

        static SerializedProperty Layers()
        {
            var audio = Load<GameObject>(BoltPath).GetComponent<BoltFlightAudio>();
            Assert.IsNotNull(audio, "Bolt_Fire has no BoltFlightAudio.");
            var layers = new SerializedObject(audio).FindProperty("layers");
            Assert.IsNotNull(layers, "BoltFlightAudio.layers not serialized.");
            return layers;
        }

        [Test]
        public void The_fire_bolt_flies_with_the_whoosh_and_the_flame_crackle()
        {
            var layers = Layers();
            var clips = Enumerable.Range(0, layers.arraySize)
                .Select(i => layers.GetArrayElementAtIndex(i).FindPropertyRelative("clip").objectReferenceValue)
                .ToList();
            CollectionAssert.AreEquivalent(new Object[]
            {
                Load<AudioClip>($"{Matthey}/FireballWhoosh.wav"),
                Load<AudioClip>($"{Legit}/FireballFlames.wav"),
            }, clips);
        }

        [Test]
        public void The_flight_layers_are_audible_without_leading()
        {
            // Play-test 2026-11-30: at 0.35 / 0.3 the whoosh and the flames were too quiet.
            var layers = Layers();
            for (var i = 0; i < layers.arraySize; i++)
            {
                var volume = layers.GetArrayElementAtIndex(i).FindPropertyRelative("volume").floatValue;
                Assert.That(volume, Is.AtLeast(0.5f).And.AtMost(0.7f), $"layer {i}");
            }
        }

        [Test]
        public void The_fire_spell_picks_the_target_or_the_surface_impact()
        {
            var effects = Load<SpellDefinition>(SpellPath).Effects;
            Assert.AreEqual(Load<AudioClip>($"{Legit}/FireImpactTarget.wav"), effects.enemyHitClip);
            Assert.AreEqual(Load<AudioClip>($"{Legit}/FireImpactSurface.wav"), effects.surfaceHitClip);
            Assert.That(effects.hitVolume, Is.GreaterThan(0f).And.AtMost(0.7f), "impacts support the action, they do not lead it");
        }
    }
}

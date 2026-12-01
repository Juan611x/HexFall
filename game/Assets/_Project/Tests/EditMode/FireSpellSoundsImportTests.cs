using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The Fire spell's real sounds, derived by art/audio/derive_fire_spell_sfx.py from two CC0 sources:
    // two loops that play on the bolt while it flies, and the two impacts (target and surface).
    public class FireSpellSoundsImportTests
    {
        const string Legit = "Assets/ThirdParty/OpenGameArt/LegitAudioFireStaff";
        const string Matthey = "Assets/ThirdParty/OpenGameArt/JulienMatthey";

        [TestCase(Legit, "FireballFlames", 3.9f, 4.1f)]
        [TestCase(Matthey, "FireballWhoosh", 1.4f, 1.6f)]
        public void The_flight_loops_are_imported_for_looping_3D_use(string folder, string name, float min, float max)
        {
            var path = $"{folder}/{name}.wav";
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            Assert.IsNotNull(clip, $"{path} not found.");
            Assert.That(clip.length, Is.InRange(min, max));
            Assert.AreEqual(1, clip.channels, "mono, spatialised by the AudioSource");
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, importer.defaultSampleSettings.loadType, "PCM in memory keeps the loop point exact");
            Assert.IsTrue(importer.defaultSampleSettings.preloadAudioData, "no load hitch on the first launch");
        }

        [TestCase("FireImpactSurface", 1.0f, 1.2f)]
        [TestCase("FireImpactTarget", 1.35f, 1.55f)]
        public void The_impacts_are_imported_as_short_mono_sounds(string name, float min, float max)
        {
            var path = $"{Legit}/{name}.wav";
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            Assert.IsNotNull(clip, $"{path} not found.");
            Assert.AreEqual(1, clip.channels);
            Assert.That(clip.length, Is.InRange(min, max));
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.AreEqual(AudioClipLoadType.CompressedInMemory, importer.defaultSampleSettings.loadType);
            Assert.IsTrue(importer.defaultSampleSettings.preloadAudioData, "no load hitch on the first hit");
        }

        [TestCase(Legit)]
        [TestCase(Matthey)]
        public void Each_source_folder_keeps_its_license(string folder)
        {
            Assert.IsTrue(File.Exists($"{folder}/LICENSE.txt"), $"{folder}/LICENSE.txt missing.");
        }
    }
}

using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The two CC0 male grunts the local wizard plays when damage gets through: short one-shots,
    // kept in memory as PCM so a hit never waits for decoding.
    public class HurtSoundsImportTests
    {
        const string Folder = "Assets/ThirdParty/OpenGameArt/HurtSoundEffects";

        [TestCase("hurt_02")]
        [TestCase("hurt_03")]
        public void The_grunts_are_imported_as_short_preloaded_one_shots(string name)
        {
            var path = $"{Folder}/{name}.mp3";
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            Assert.IsNotNull(clip, $"{path} not found.");
            Assert.That(clip.length, Is.InRange(0.1f, 3f), "a grunt, not a loop");
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, importer.defaultSampleSettings.loadType, "PCM in memory, no decode on the first hit");
            Assert.IsTrue(importer.defaultSampleSettings.preloadAudioData, "no load hitch on the first hit");
            Assert.IsTrue(importer.forceToMono, "played in 2D, one channel is enough");
        }

        [Test]
        public void The_source_folder_keeps_its_license()
        {
            Assert.IsTrue(File.Exists($"{Folder}/LICENSE.txt"), $"{Folder}/LICENSE.txt missing.");
        }
    }
}

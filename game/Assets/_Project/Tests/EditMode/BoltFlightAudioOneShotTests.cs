using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using HexFall.World;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // One-shot and variant layers of the projectile flight sound: a layer can play once from the start instead
    // of looping, and can pick a random clip from a set on every launch (the three rocks of the Earth spell
    // each whoosh once, differently). AudioSource.isPlaying is unreliable without an audio device, so the tests
    // read the sources' configuration and BoltFlightAudio.Active.
    public class BoltFlightAudioOneShotTests
    {
        private readonly List<Object> _made = new List<Object>();
        private SoundSettingsState _savedSound;

        [SetUp]
        public void SetUp()
        {
            _savedSound = new PlayerPrefsSoundSettingsStore().Load();
            SetEffectsLevel(100);
        }

        [TearDown]
        public void TearDown()
        {
            new PlayerPrefsSoundSettingsStore().Save(_savedSound);
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private static void SetEffectsLevel(int level) =>
            new PlayerPrefsSoundSettingsStore().Save(new SoundSettingsState(false, SoundSettings.MaxLevel, false, level, false));

        private T Track<T>(T o) where T : Object
        {
            _made.Add(o);
            return o;
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(target, value);

        private AudioClip NewClip(string name) => Track(AudioClip.Create(name, 4800, 1, 48000, false));

        private AudioClip[] NewClips(int count)
        {
            var clips = new AudioClip[count];
            for (var i = 0; i < count; i++) clips[i] = NewClip("swish" + i);
            return clips;
        }

        private static BoltFlightAudio.Layer Loop(AudioClip clip, float volume) =>
            new BoltFlightAudio.Layer { clip = clip, volume = volume };

        private static BoltFlightAudio.Layer Once(AudioClip clip, float volume) =>
            new BoltFlightAudio.Layer { clip = clip, volume = volume, playOnce = true };

        private static BoltFlightAudio.Layer OnceOf(AudioClip[] variants, float volume) =>
            new BoltFlightAudio.Layer { variants = variants, volume = volume, playOnce = true };

        private BoltFlightAudio NewAudio(params BoltFlightAudio.Layer[] layers)
        {
            var audio = Track(new GameObject("Bolt")).AddComponent<BoltFlightAudio>();
            Set(audio, "layers", layers);
            return audio;
        }

        // ---- playOnce ----

        [Test]
        public void APlayOnceLayerBuildsANonLoopingSourceStartingAtTheBeginning()
        {
            var clip = NewClip("swish");
            var audio = NewAudio(Once(clip, 0.7f));

            audio.Play();

            Assert.AreEqual(1, audio.Sources.Count);
            Assert.AreSame(clip, audio.Sources[0].clip);
            Assert.IsFalse(audio.Sources[0].loop);
            Assert.IsFalse(audio.Sources[0].playOnAwake);
            Assert.AreEqual(1f, audio.Sources[0].spatialBlend, 0.0001f);
            Assert.AreEqual(0f, audio.Sources[0].time, 0.0001f, "a one-shot never starts mid-clip");
            Assert.IsTrue(audio.Active);
        }

        [Test]
        public void APlayOnceLayerStartsAtTheBeginningOnEveryReplay()
        {
            var audio = NewAudio(Once(NewClip("swish"), 1f));

            for (var i = 0; i < 20; i++)
            {
                audio.Play();
                Assert.AreEqual(0f, audio.Sources[0].time, 0.0001f);
                audio.Stop();
            }
        }

        [Test]
        public void ALayerWithoutPlayOnceStillLoops()
        {
            var audio = NewAudio(Loop(NewClip("whoosh"), 1f));

            audio.Play();

            Assert.IsTrue(audio.Sources[0].loop);
        }

        [Test]
        public void APlayOnceLayerVolumeIsScaledByTheEffectsLevel()
        {
            SetEffectsLevel(50);
            var audio = NewAudio(Once(NewClip("swish"), 0.8f), OnceOf(NewClips(2), 0.4f));

            audio.Play();

            Assert.AreEqual(0.4f, audio.Sources[0].volume, 0.0001f);
            Assert.AreEqual(0.2f, audio.Sources[1].volume, 0.0001f);
        }

        [Test]
        public void TheEffectsLevelIsReadAgainWhenAOneShotReplays()
        {
            var audio = NewAudio(Once(NewClip("swish"), 0.8f));
            audio.Play();
            Assert.AreEqual(0.8f, audio.Sources[0].volume, 0.0001f, "setup: full level");
            audio.Stop();

            SetEffectsLevel(25);
            audio.Play();

            Assert.AreEqual(0.2f, audio.Sources[0].volume, 0.0001f);
        }

        // ---- variants ----

        [Test]
        public void ALayerWithVariantsAndNoClipBuildsASource()
        {
            var variants = NewClips(3);
            var audio = NewAudio(OnceOf(variants, 1f));

            audio.Play();

            Assert.AreEqual(1, audio.Sources.Count);
            Assert.IsFalse(audio.Sources[0].loop);
        }

        [Test]
        public void PlayAssignsOneOfTheVariantsToTheSource()
        {
            var variants = NewClips(4);
            var audio = NewAudio(OnceOf(variants, 1f));

            audio.Play();

            CollectionAssert.Contains(variants, audio.Sources[0].clip);
        }

        [Test]
        public void TheVariantsTakePrecedenceOverTheClipField()
        {
            var ignored = NewClip("ignored");
            var variants = NewClips(3);
            var audio = NewAudio(new BoltFlightAudio.Layer { clip = ignored, variants = variants, volume = 1f, playOnce = true });

            for (var i = 0; i < 10; i++)
            {
                audio.Play();
                Assert.AreNotSame(ignored, audio.Sources[0].clip);
                CollectionAssert.Contains(variants, audio.Sources[0].clip);
            }
        }

        [Test]
        public void ALayerWithVariantsPicksTheOneTheRandomValueSelects()
        {
            var variants = NewClips(5);
            var audio = NewAudio(OnceOf(variants, 1f));

            Random.InitState(1234);
            var expected = variants[BoltFlightAudio.PickVariant(variants.Length, Random.value)];
            Random.InitState(1234);
            audio.Play();

            Assert.AreSame(expected, audio.Sources[0].clip,
                "Play takes exactly one UnityEngine.Random.value per variant layer to pick");
        }

        [Test]
        public void ReplayingKeepsTheSameSourceAndPicksFromTheSetAgain()
        {
            var variants = NewClips(3);
            var audio = NewAudio(OnceOf(variants, 1f));
            audio.Play();
            var source = audio.Sources[0];

            for (var i = 0; i < 30; i++)
            {
                audio.Stop();
                audio.Play();
                Assert.AreSame(source, audio.Sources[0]);
                CollectionAssert.Contains(variants, audio.Sources[0].clip);
            }

            Assert.AreEqual(1, audio.Sources.Count);
            Assert.AreEqual(1, audio.GetComponents<AudioSource>().Length);
        }

        [Test]
        public void ReplayingEventuallyPicksDifferentVariants()
        {
            var variants = NewClips(4);
            var audio = NewAudio(OnceOf(variants, 1f));
            var seen = new HashSet<AudioClip>();

            Random.InitState(7);
            for (var i = 0; i < 60; i++)
            {
                audio.Play();
                seen.Add(audio.Sources[0].clip);
            }

            Assert.Greater(seen.Count, 1, "the rocks must not all whoosh the same");
        }

        [Test]
        public void ALayerWithNeitherClipNorVariantsIsSkipped()
        {
            var clip = NewClip("whoosh");
            var audio = NewAudio(
                new BoltFlightAudio.Layer { volume = 1f, playOnce = true },
                new BoltFlightAudio.Layer { variants = new AudioClip[0], volume = 1f, playOnce = true },
                Loop(clip, 1f));

            audio.Play();

            Assert.AreEqual(1, audio.Sources.Count);
            Assert.AreSame(clip, audio.Sources[0].clip);
        }

        [TestCase(4, 0f, 0)]
        [TestCase(4, 0.5f, 2)]
        [TestCase(4, 0.999f, 3)]
        [TestCase(4, 0.25f, 1)]
        [TestCase(1, 0.7f, 0)]
        [TestCase(3, 1f, 2)]
        [TestCase(3, 1.5f, 2)]
        [TestCase(3, -0.2f, 0)]
        [TestCase(0, 0.5f, -1)]
        public void PickVariantMapsTheRandomValueToAnIndex(int count, float random, int expected)
        {
            Assert.AreEqual(expected, BoltFlightAudio.PickVariant(count, random));
        }

        // ---- mixing and stopping ----

        [Test]
        public void ALoopAndAOneShotWithVariantsBuildTwoSourcesWithTheirOwnLoopFlags()
        {
            var loopClip = NewClip("whoosh");
            var variants = NewClips(3);
            var audio = NewAudio(Loop(loopClip, 0.5f), OnceOf(variants, 0.9f));

            audio.Play();

            Assert.AreEqual(2, audio.Sources.Count);
            Assert.AreSame(loopClip, audio.Sources[0].clip);
            Assert.IsTrue(audio.Sources[0].loop);
            Assert.IsFalse(audio.Sources[1].loop);
            CollectionAssert.Contains(variants, audio.Sources[1].clip);
            Assert.AreEqual(0f, audio.Sources[1].time, 0.0001f);
        }

        [Test]
        public void ASkippedLayerDoesNotShiftTheOneShotsSource()
        {
            var variants = NewClips(2);
            var audio = NewAudio(new BoltFlightAudio.Layer { volume = 1f }, OnceOf(variants, 0.6f));

            audio.Play();

            Assert.AreEqual(1, audio.Sources.Count);
            Assert.AreEqual(0.6f, audio.Sources[0].volume, 0.0001f);
            CollectionAssert.Contains(variants, audio.Sources[0].clip);
        }

        [Test]
        public void StopClearsActiveWithOneShotLayersToo()
        {
            var audio = NewAudio(Loop(NewClip("whoosh"), 1f), OnceOf(NewClips(3), 1f));
            audio.Play();
            Assert.IsTrue(audio.Active, "setup: playing");

            audio.Stop();

            Assert.IsFalse(audio.Active);
            Assert.AreEqual(2, audio.Sources.Count);
        }

        [Test]
        public void StopWithOnlyAOneShotLayerDoesNotThrowAndPlayWorksAgain()
        {
            var audio = NewAudio(OnceOf(NewClips(2), 1f));
            audio.Play();

            Assert.DoesNotThrow(audio.Stop);
            Assert.IsFalse(audio.Active);

            audio.Play();
            Assert.IsTrue(audio.Active);
            Assert.AreEqual(1, audio.Sources.Count);
        }
    }
}

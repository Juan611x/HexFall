using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using HexFall.Player.Spells;
using HexFall.World;
using HexFall.World.RuneCircles;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // Every audio reader shares GameSettings.Sound, so a mixer change reaches sounds that are already playing.
    // EditMode runs no lifecycle messages, so the tests send them by reflection.
    public class LiveAudioTests
    {
        private readonly List<Object> _made = new List<Object>();
        private SoundSettings _sound;

        [SetUp]
        public void SetUp()
        {
            _sound = new SoundSettings();
            GameSettings.Replace(_sound, null, null);
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.Reload();
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private T Track<T>(T o) where T : Object
        {
            _made.Add(o);
            return o;
        }

        private GameObject NewObject() => Track(new GameObject("LiveAudio"));

        private AudioClip NewClip() => Track(AudioClip.Create("loop", 4800, 1, 48000, false));

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(target, value);

        // A component without the message simply does not react, which the assertion after it reports.
        private static object Send(object target, string message) =>
            target.GetType().GetMethod(message, BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(target, null);

        [Test]
        public void TheSharedEffectsLevelIsTheOneOneShotsUse()
        {
            _sound.SetLevel(SoundChannel.Effects, 30);
            _sound.SetMasterLevel(50);

            Assert.AreEqual(0.15f, SpatialSfx.EffectsLevel(), 0.0001f);
            Assert.AreEqual(0.15f, EffectsVolume.Current(), 0.0001f);
        }

        [Test]
        public void MapMusicFollowsTheMusicLevelWhileItPlays()
        {
            var go = NewObject();
            var source = go.AddComponent<AudioSource>();
            var music = go.AddComponent<MapMusic>();
            Set(music, "volume", 0.4f);
            Set(music, "fadeInSeconds", 0f);
            Send(music, "OnEnable");
            Assert.AreEqual(0.4f, source.volume, 0.0001f, "setup: full level");

            _sound.SetLevel(SoundChannel.Music, 50);
            Send(music, "Update");

            Assert.AreEqual(0.2f, source.volume, 0.0001f);
        }

        [Test]
        public void TheMenuThemeFollowsMusicAndTheForestLayerFollowsAmbience()
        {
            var menu = NewObject().AddComponent<MenuBootstrap>();
            var library = Track(ScriptableObject.CreateInstance<MenuAudioLibrary>());
            library.themeVolume = 0.5f;
            library.ambientVolume = 0.4f;
            library.musicFadeInSeconds = 0f;
            var theme = NewObject().AddComponent<AudioSource>();
            var forest = NewObject().AddComponent<AudioSource>();
            Set(menu, "audioLibrary", library);
            Set(menu, "themeAudioSource", theme);
            Set(menu, "ambientAudioSource", forest);
            var player = (MenuMusicPlayer)Send(menu, "CreateMusic");
            player.Begin();
            player.Tick(0f);
            Assert.AreEqual(0.5f, theme.volume, 0.0001f, "setup: full theme");
            Assert.AreEqual(0.4f, forest.volume, 0.0001f, "setup: full forest");

            _sound.SetLevel(SoundChannel.Music, 50);
            _sound.SetLevel(SoundChannel.Ambience, 25);
            player.Tick(0.1f);

            Assert.AreEqual(0.25f, theme.volume, 0.0001f);
            Assert.AreEqual(0.1f, forest.volume, 0.0001f);
        }

        [Test]
        public void AnOrbLoopFollowsTheAmbienceLevelWhileItPlays()
        {
            var go = NewObject();
            var source = go.AddComponent<AudioSource>();
            var orb = go.AddComponent<FireOrbAudio>();
            orb.Configure(source, 0.6f);
            _sound.SetLevel(SoundChannel.Ambience, 50);
            Send(orb, "OnEnable");
            Assert.AreEqual(0.3f, source.volume, 0.0001f, "on enable");

            _sound.SetChannelMuted(SoundChannel.Ambience, true);
            Send(orb, "Update");

            Assert.AreEqual(0f, source.volume, 0.0001f);
        }

        [Test]
        public void ARuneCircleLoopFollowsTheAmbienceLevelWhileItPlays()
        {
            var circle = NewObject().AddComponent<RuneCircleAudio>();
            circle.ConfigureAmbient(NewClip(), 0.5f);
            _sound.SetLevel(SoundChannel.Effects, 0);
            var source = circle.Build();
            Assert.AreEqual(0.5f, source.volume, 0.0001f, "the effects level does not touch ambience");

            _sound.SetLevel(SoundChannel.Ambience, 40);
            Send(circle, "Update");

            Assert.AreEqual(0.2f, source.volume, 0.0001f);
        }

        [Test]
        public void AHeldBeamFollowsTheEffectsLevelWithoutRestartingItsLoop()
        {
            var effects = new SpellDefinition.SpellEffects { surfaceHitClip = NewClip(), hitVolume = 0.8f };
            var impact = NewObject().AddComponent<BeamImpactAudio>();
            impact.Show(true, false, Vector3.zero, effects);

            _sound.SetLevel(SoundChannel.Effects, 50);
            impact.Show(true, false, Vector3.zero, effects);

            Assert.AreEqual(0.4f, impact.Source.volume, 0.0001f);
            Assert.AreEqual(1, impact.Starts);
        }
    }
}

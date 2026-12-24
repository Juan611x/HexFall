using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    public class SettingsStoreTests
    {
        private SettingsPrefsSnapshot _prefs;

        [SetUp]
        public void SetUp() => _prefs = SettingsPrefsSnapshot.TakeAndClear();

        [TearDown]
        public void TearDown() => _prefs.Restore();

        [Test]
        public void EmptyPrefsLoadTheDefaults()
        {
            var sound = new SoundSettings(new PlayerPrefsSoundSettingsStore().Load());
            var controls = new ControlSettings(new PlayerPrefsControlSettingsStore().Load());
            var display = new DisplaySettings(new PlayerPrefsDisplaySettingsStore().Load());

            Assert.AreEqual(100, sound.MasterLevel);
            Assert.AreEqual(100, sound.GetLevel(SoundChannel.Ambience));
            Assert.IsFalse(sound.IsChannelMuted(SoundChannel.Ambience));
            Assert.AreEqual(1f, controls.MouseSensitivity);
            Assert.IsFalse(controls.InvertY);
            Assert.AreEqual(40, display.FieldOfView);
            Assert.IsFalse(display.ShowFps);
        }

        [Test]
        public void OldSoundSavesLoadUnchanged()
        {
            PlayerPrefs.SetInt("hexfall.sound.master_muted", 1);
            PlayerPrefs.SetInt("hexfall.sound.music_level", 35);
            PlayerPrefs.SetInt("hexfall.sound.music_muted", 1);
            PlayerPrefs.SetInt("hexfall.sound.effects_level", 60);
            PlayerPrefs.SetInt("hexfall.sound.effects_muted", 0);

            var sound = new SoundSettings(new PlayerPrefsSoundSettingsStore().Load());

            Assert.IsTrue(sound.MasterMuted);
            Assert.AreEqual(35, sound.GetLevel(SoundChannel.Music));
            Assert.IsTrue(sound.IsChannelMuted(SoundChannel.Music));
            Assert.AreEqual(60, sound.GetLevel(SoundChannel.Effects));
            Assert.IsFalse(sound.IsChannelMuted(SoundChannel.Effects));
            Assert.AreEqual(100, sound.MasterLevel);
            Assert.AreEqual(100, sound.GetLevel(SoundChannel.Ambience));
            Assert.IsFalse(sound.IsChannelMuted(SoundChannel.Ambience));
        }

        [Test]
        public void SoundRoundTrips()
        {
            var store = new PlayerPrefsSoundSettingsStore();
            store.Save(new SoundSettingsState(true, 5, true, 10, false, masterLevel: 15, ambienceLevel: 20, ambienceMuted: true));

            var state = store.Load();

            Assert.IsTrue(state.MasterMuted);
            Assert.AreEqual(15, state.MasterLevel);
            Assert.AreEqual(5, state.MusicLevel);
            Assert.IsTrue(state.MusicMuted);
            Assert.AreEqual(10, state.EffectsLevel);
            Assert.IsFalse(state.EffectsMuted);
            Assert.AreEqual(20, state.AmbienceLevel);
            Assert.IsTrue(state.AmbienceMuted);
        }

        [Test]
        public void ControlsRoundTrip()
        {
            var store = new PlayerPrefsControlSettingsStore();
            store.Save(new ControlSettingsState(2.3f, true));

            var state = store.Load();

            Assert.AreEqual(2.3f, state.MouseSensitivity);
            Assert.IsTrue(state.InvertY);
        }

        [Test]
        public void DisplayRoundTrips()
        {
            var store = new PlayerPrefsDisplaySettingsStore();
            store.Save(new DisplaySettingsState(55, true));

            var state = store.Load();

            Assert.AreEqual(55, state.FieldOfView);
            Assert.IsTrue(state.ShowFps);
        }
    }
}

using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class GameSettingsTests
    {
        private SettingsPrefsSnapshot _prefs;

        [SetUp]
        public void SetUp()
        {
            _prefs = SettingsPrefsSnapshot.TakeAndClear();
            GameSettings.Reload();
        }

        [TearDown]
        public void TearDown()
        {
            _prefs.Restore();
            GameSettings.Reload();
        }

        [Test]
        public void EveryAccessSharesOneInstance()
        {
            Assert.AreSame(GameSettings.Sound, GameSettings.Sound);
            Assert.AreSame(GameSettings.Controls, GameSettings.Controls);
            Assert.AreSame(GameSettings.Display, GameSettings.Display);
        }

        [Test]
        public void LoadsWhatWasSaved()
        {
            new PlayerPrefsDisplaySettingsStore().Save(new DisplaySettingsState(61, true));
            Assert.AreEqual(61, GameSettings.Display.FieldOfView);
        }

        [Test]
        public void EveryChangeIsSaved()
        {
            GameSettings.Sound.SetMasterLevel(45);
            GameSettings.Controls.SetInvertY(true);
            GameSettings.Display.SetFieldOfView(50);

            Assert.AreEqual(45, new PlayerPrefsSoundSettingsStore().Load().MasterLevel);
            Assert.IsTrue(new PlayerPrefsControlSettingsStore().Load().InvertY);
            Assert.AreEqual(50, new PlayerPrefsDisplaySettingsStore().Load().FieldOfView);
        }

        [Test]
        public void ReloadReadsPrefsAgainAndDetachesTheOldInstances()
        {
            var sound = GameSettings.Sound;
            var controls = GameSettings.Controls;
            var display = GameSettings.Display;

            GameSettings.Reload();
            sound.SetMasterLevel(10);
            controls.SetInvertY(true);
            display.SetShowFps(true);

            Assert.AreNotSame(sound, GameSettings.Sound);
            Assert.AreNotSame(controls, GameSettings.Controls);
            Assert.AreNotSame(display, GameSettings.Display);
            Assert.AreEqual(100, GameSettings.Sound.MasterLevel);
            Assert.IsFalse(GameSettings.Controls.InvertY);
            Assert.IsFalse(GameSettings.Display.ShowFps);
        }

        [Test]
        public void ReplacedInstancesAreSharedAndNeverWrittenToPrefs()
        {
            var sound = new SoundSettings();
            var controls = new ControlSettings();
            var display = new DisplaySettings();

            GameSettings.Replace(sound, controls, display);
            sound.SetMasterLevel(10);
            controls.SetInvertY(true);
            display.SetShowFps(true);

            Assert.AreSame(sound, GameSettings.Sound);
            Assert.AreSame(controls, GameSettings.Controls);
            Assert.AreSame(display, GameSettings.Display);
            Assert.AreEqual(100, new PlayerPrefsSoundSettingsStore().Load().MasterLevel);
            Assert.IsFalse(new PlayerPrefsControlSettingsStore().Load().InvertY);
            Assert.IsFalse(new PlayerPrefsDisplaySettingsStore().Load().ShowFps);
        }
    }
}

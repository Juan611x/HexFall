using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class DisplaySettingsTests
    {
        private DisplaySettings _settings;
        private int _changes;

        [SetUp]
        public void SetUp()
        {
            _settings = new DisplaySettings();
            _changes = 0;
            _settings.Changed += () => _changes++;
        }

        [Test]
        public void Defaults()
        {
            Assert.AreEqual(40, _settings.FieldOfView);
            Assert.IsFalse(_settings.ShowFps);
        }

        [TestCase(0, 35)]
        [TestCase(35, 35)]
        [TestCase(52, 52)]
        [TestCase(120, 65)]
        public void FieldOfViewIsClamped(int requested, int expected)
        {
            _settings.SetFieldOfView(requested);
            Assert.AreEqual(expected, _settings.FieldOfView);
        }

        [Test]
        public void LoadedFieldOfViewIsClamped()
        {
            var settings = new DisplaySettings(new DisplaySettingsState(500, true));
            Assert.AreEqual(65, settings.FieldOfView);
            Assert.IsTrue(settings.ShowFps);
        }

        [Test]
        public void ChangedIsRaisedOnlyOnARealChange()
        {
            _settings.SetFieldOfView(40);
            _settings.SetShowFps(false);
            Assert.AreEqual(0, _changes);

            _settings.SetFieldOfView(50);
            _settings.SetShowFps(true);
            Assert.AreEqual(2, _changes);
        }

        [Test]
        public void StateRoundTripsThroughSnapshot()
        {
            _settings.SetFieldOfView(57);
            _settings.SetShowFps(true);

            var copy = new DisplaySettings(_settings.ToState());

            Assert.AreEqual(57, copy.FieldOfView);
            Assert.IsTrue(copy.ShowFps);
        }

        [Test]
        public void ResetToDefaultsNotifiesOnceAndOnlyIfSomethingChanged()
        {
            _settings.ResetToDefaults();
            Assert.AreEqual(0, _changes);

            _settings.SetFieldOfView(60);
            _settings.SetShowFps(true);
            _changes = 0;
            _settings.ResetToDefaults();

            Assert.AreEqual(1, _changes);
            Assert.AreEqual(40, _settings.FieldOfView);
            Assert.IsFalse(_settings.ShowFps);
        }
    }
}

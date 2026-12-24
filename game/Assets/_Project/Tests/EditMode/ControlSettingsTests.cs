using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class ControlSettingsTests
    {
        private ControlSettings _settings;
        private int _changes;

        [SetUp]
        public void SetUp()
        {
            _settings = new ControlSettings();
            _changes = 0;
            _settings.Changed += () => _changes++;
        }

        [Test]
        public void Defaults()
        {
            Assert.AreEqual(1f, _settings.MouseSensitivity);
            Assert.IsFalse(_settings.InvertY);
        }

        [TestCase(-5f, 0.1f)]
        [TestCase(0f, 0.1f)]
        [TestCase(9f, 3f)]
        [TestCase(1.24f, 1.2f)]
        [TestCase(1.26f, 1.3f)]
        public void SensitivityIsClampedAndSnappedToSteps(float requested, float expected)
        {
            _settings.SetMouseSensitivity(requested);
            Assert.AreEqual(expected, _settings.MouseSensitivity);
        }

        [Test]
        public void SteppingUpAndDownDoesNotDrift()
        {
            for (var i = 0; i < 20; i++)
            {
                _settings.SetMouseSensitivity(_settings.MouseSensitivity + ControlSettings.SensitivityStep);
            }

            Assert.AreEqual(3f, _settings.MouseSensitivity);
            for (var i = 0; i < 20; i++)
            {
                _settings.SetMouseSensitivity(_settings.MouseSensitivity - ControlSettings.SensitivityStep);
            }

            Assert.AreEqual(1f, _settings.MouseSensitivity);
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void NonFiniteSensitivityIsIgnored(float requested)
        {
            _settings.SetMouseSensitivity(2f);
            _changes = 0;
            _settings.SetMouseSensitivity(requested);
            Assert.AreEqual(2f, _settings.MouseSensitivity);
            Assert.AreEqual(0, _changes);
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void NonFiniteLoadedSensitivityFallsBackToTheDefault(float loaded)
        {
            var settings = new ControlSettings(new ControlSettingsState(loaded, true));
            Assert.AreEqual(1f, settings.MouseSensitivity);
            Assert.IsTrue(settings.InvertY);
        }

        [Test]
        public void LoadedSensitivityIsClampedAndSnapped()
        {
            var settings = new ControlSettings(new ControlSettingsState(12.34f, false));
            Assert.AreEqual(3f, settings.MouseSensitivity);
        }

        [Test]
        public void ChangedIsRaisedOnlyOnARealChange()
        {
            _settings.SetMouseSensitivity(1.04f);
            _settings.SetInvertY(false);
            Assert.AreEqual(0, _changes);

            _settings.SetMouseSensitivity(1.5f);
            _settings.SetInvertY(true);
            Assert.AreEqual(2, _changes);
        }

        [Test]
        public void StateRoundTripsThroughSnapshot()
        {
            _settings.SetMouseSensitivity(0.4f);
            _settings.SetInvertY(true);

            var copy = new ControlSettings(_settings.ToState());

            Assert.AreEqual(0.4f, copy.MouseSensitivity);
            Assert.IsTrue(copy.InvertY);
        }

        [Test]
        public void ResetToDefaultsNotifiesOnceAndOnlyIfSomethingChanged()
        {
            _settings.ResetToDefaults();
            Assert.AreEqual(0, _changes);

            _settings.SetMouseSensitivity(2.5f);
            _settings.SetInvertY(true);
            _changes = 0;
            _settings.ResetToDefaults();

            Assert.AreEqual(1, _changes);
            Assert.AreEqual(1f, _settings.MouseSensitivity);
            Assert.IsFalse(_settings.InvertY);
        }
    }
}

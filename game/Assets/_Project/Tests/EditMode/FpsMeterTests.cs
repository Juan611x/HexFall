using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class FpsMeterTests
    {
        [Test]
        public void It_reports_the_average_rate_once_a_window_is_full()
        {
            var meter = new FpsMeter();

            // Frame times that add up exactly: the sixteenth fills the quarter of a second.
            for (var i = 0; i < 15; i++) Assert.IsFalse(meter.Sample(1f / 64f));
            Assert.IsTrue(meter.Sample(1f / 64f));

            Assert.AreEqual(64, meter.Fps);
        }

        [Test]
        public void Uneven_frames_are_averaged_and_each_window_starts_over()
        {
            var meter = new FpsMeter();

            meter.Sample(0.05f);
            meter.Sample(0.15f);
            Assert.IsTrue(meter.Sample(0.1f));
            Assert.AreEqual(10, meter.Fps);

            Assert.IsTrue(meter.Sample(0.5f));
            Assert.AreEqual(2, meter.Fps);
        }

        [Test]
        public void Frames_that_take_no_time_are_ignored()
        {
            var meter = new FpsMeter();

            Assert.IsFalse(meter.Sample(0f));
            Assert.IsFalse(meter.Sample(-1f));

            Assert.AreEqual(0, meter.Fps);
        }
    }
}

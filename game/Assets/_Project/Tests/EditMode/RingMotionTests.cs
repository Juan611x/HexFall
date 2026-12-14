using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // The pure timing curves behind the HUD ring motion: idle is exactly the resting look, the effect peaks
    // mid-way, settles back by its duration, restarts on a retrigger and ignores non-finite times.
    public class RingMotionTests
    {
        // ---- RingPulse ----

        [Test]
        public void An_untriggered_pulse_is_at_rest()
        {
            var pulse = new RingPulse();
            Assert.AreEqual(1f, pulse.Sample(5f));
            Assert.IsFalse(pulse.IsActive(5f));
        }

        [Test]
        public void The_pulse_peaks_in_the_middle_at_the_configured_growth()
        {
            var pulse = new RingPulse(0.4f, 0.04f);
            pulse.Trigger(1f);
            Assert.IsTrue(pulse.IsActive(1.1f));
            Assert.AreEqual(1.04f, pulse.Sample(1.2f), 1e-4f);
            Assert.Greater(pulse.Sample(1.1f), 1f);
            Assert.Less(pulse.Sample(1.1f), pulse.Sample(1.2f));
            Assert.Less(pulse.Sample(1.3f), pulse.Sample(1.2f));
        }

        [Test]
        public void The_pulse_settles_to_exact_rest_at_its_duration()
        {
            var pulse = new RingPulse(0.4f, 0.04f);
            pulse.Trigger(1f);
            Assert.AreEqual(1f, pulse.Sample(1.4f));
            Assert.IsFalse(pulse.IsActive(1.4f));
        }

        [Test]
        public void The_default_pulse_peaks_near_four_percent_within_half_a_second()
        {
            Assert.AreEqual(0.04f, RingPulse.DefaultPeakGrowth, 1e-6f);
            Assert.LessOrEqual(RingPulse.DefaultDuration, 0.45f);
            Assert.GreaterOrEqual(RingPulse.DefaultDuration, 0.35f);
        }

        [Test]
        public void Retriggering_the_pulse_restarts_it_and_a_reset_stops_it()
        {
            var pulse = new RingPulse(0.4f, 0.04f);
            pulse.Trigger(1f);
            pulse.Trigger(1.3f);
            Assert.AreEqual(1.04f, pulse.Sample(1.5f), 1e-4f);
            Assert.IsTrue(pulse.IsActive(1.6f));
            pulse.Reset();
            Assert.IsFalse(pulse.IsActive(1.6f));
        }

        [Test]
        public void The_pulse_ignores_non_finite_times()
        {
            var pulse = new RingPulse(0.4f, 0.04f);
            pulse.Trigger(float.NaN);
            Assert.IsFalse(pulse.IsActive(1f));
            pulse.Trigger(1f);
            Assert.AreEqual(1f, pulse.Sample(float.NaN));
            Assert.AreEqual(1f, pulse.Sample(float.NegativeInfinity));
        }
    }
}

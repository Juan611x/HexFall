using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // The pure timing curves behind the HUD ring motion: idle is exactly the resting look, the effect peaks
    // mid-way, settles back by its duration, restarts on a retrigger and ignores non-finite times.
    public class RingMotionTests
    {
        // ---- RingGlint ----

        [Test]
        public void An_untriggered_glint_is_at_rest()
        {
            var sample = new RingGlint().Sample(5f);
            Assert.AreEqual(0f, sample.Flash);
            Assert.AreEqual(0f, sample.RotationDegrees);
            Assert.IsFalse(new RingGlint().IsActive(5f));
        }

        [Test]
        public void The_glint_flashes_most_in_the_middle_and_is_active_meanwhile()
        {
            var glint = new RingGlint(0.4f);
            glint.Trigger(1f);
            Assert.IsTrue(glint.IsActive(1.1f));
            Assert.AreEqual(1f, glint.Sample(1.2f).Flash, 1e-4f);
            Assert.Greater(glint.Sample(1.1f).Flash, 0f);
            Assert.Less(glint.Sample(1.1f).Flash, glint.Sample(1.2f).Flash);
            Assert.Less(glint.Sample(1.3f).Flash, glint.Sample(1.2f).Flash);
        }

        [Test]
        public void The_glint_travels_a_full_turn_and_ends_at_rest_rotation()
        {
            var glint = new RingGlint(0.4f);
            glint.Trigger(1f);
            Assert.AreEqual(360f, glint.Sample(1f).RotationDegrees, 1e-3f);
            Assert.Less(glint.Sample(1.2f).RotationDegrees, glint.Sample(1.1f).RotationDegrees);
            Assert.Greater(glint.Sample(1.39f).RotationDegrees, 0f);
        }

        [Test]
        public void The_glint_settles_to_exact_rest_at_its_duration()
        {
            var glint = new RingGlint(0.4f);
            glint.Trigger(1f);
            var sample = glint.Sample(1.4f);
            Assert.AreEqual(0f, sample.Flash);
            Assert.AreEqual(0f, sample.RotationDegrees);
            Assert.IsFalse(glint.IsActive(1.4f));
            Assert.AreEqual(0f, glint.Sample(9f).Flash);
        }

        [Test]
        public void A_glint_before_its_trigger_time_is_at_rest()
        {
            var glint = new RingGlint(0.4f);
            glint.Trigger(5f);
            Assert.AreEqual(0f, glint.Sample(4f).Flash);
        }

        [Test]
        public void Retriggering_the_glint_restarts_it()
        {
            var glint = new RingGlint(0.4f);
            glint.Trigger(1f);
            glint.Trigger(1.3f);
            Assert.AreEqual(360f, glint.Sample(1.3f).RotationDegrees, 1e-3f);
            Assert.IsTrue(glint.IsActive(1.6f));
            Assert.IsFalse(glint.IsActive(1.7f));
        }

        [Test]
        public void The_glint_ignores_non_finite_times()
        {
            var glint = new RingGlint(0.4f);
            glint.Trigger(float.NaN);
            glint.Trigger(float.PositiveInfinity);
            Assert.IsFalse(glint.IsActive(1f));
            glint.Trigger(1f);
            Assert.AreEqual(0f, glint.Sample(float.NaN).Flash);
            Assert.IsFalse(glint.IsActive(float.NaN));
        }

        [Test]
        public void A_reset_glint_is_at_rest()
        {
            var glint = new RingGlint(0.4f);
            glint.Trigger(1f);
            glint.Reset();
            Assert.IsFalse(glint.IsActive(1.1f));
        }

        // ---- RingPulse ----

        [Test]
        public void An_untriggered_pulse_is_at_rest()
        {
            var pulse = new RingPulse();
            Assert.AreEqual(1f, pulse.Sample(5f).Scale);
            Assert.AreEqual(0f, pulse.Sample(5f).Flash);
            Assert.IsFalse(pulse.IsActive(5f));
        }

        [Test]
        public void The_pulse_peaks_in_the_middle_at_the_configured_growth()
        {
            var pulse = new RingPulse(0.4f, 0.04f);
            pulse.Trigger(1f);
            Assert.IsTrue(pulse.IsActive(1.1f));
            Assert.AreEqual(1.04f, pulse.Sample(1.2f).Scale, 1e-4f);
            Assert.AreEqual(1f, pulse.Sample(1.2f).Flash, 1e-4f);
            Assert.Greater(pulse.Sample(1.1f).Scale, 1f);
            Assert.Less(pulse.Sample(1.1f).Scale, pulse.Sample(1.2f).Scale);
            Assert.Less(pulse.Sample(1.3f).Scale, pulse.Sample(1.2f).Scale);
        }

        [Test]
        public void The_pulse_settles_to_exact_rest_at_its_duration()
        {
            var pulse = new RingPulse(0.4f, 0.04f);
            pulse.Trigger(1f);
            Assert.AreEqual(1f, pulse.Sample(1.4f).Scale);
            Assert.AreEqual(0f, pulse.Sample(1.4f).Flash);
            Assert.IsFalse(pulse.IsActive(1.4f));
        }

        [Test]
        public void The_default_pulse_peaks_near_four_percent_within_half_a_second()
        {
            Assert.AreEqual(0.04f, RingPulse.DefaultPeakGrowth, 1e-6f);
            Assert.LessOrEqual(RingPulse.DefaultDuration, 0.45f);
            Assert.GreaterOrEqual(RingPulse.DefaultDuration, 0.35f);
            Assert.LessOrEqual(RingGlint.DefaultDuration, 0.5f);
            Assert.GreaterOrEqual(RingGlint.DefaultDuration, 0.4f);
        }

        [Test]
        public void Retriggering_the_pulse_restarts_it_and_a_reset_stops_it()
        {
            var pulse = new RingPulse(0.4f, 0.04f);
            pulse.Trigger(1f);
            pulse.Trigger(1.3f);
            Assert.AreEqual(1.04f, pulse.Sample(1.5f).Scale, 1e-4f);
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
            Assert.AreEqual(1f, pulse.Sample(float.NaN).Scale);
            Assert.AreEqual(1f, pulse.Sample(float.NegativeInfinity).Scale);
        }
    }
}

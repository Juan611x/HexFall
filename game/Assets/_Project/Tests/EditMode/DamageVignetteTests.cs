using HexFall.Player;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // The pure side of the ink vignette: how strongly a hit darkens the screen edges, how hits stack, how the ink
    // fades away and which edge it favours.
    public class DamageVignetteTests
    {
        // --- Strength of a hit ---

        [Test]
        public void A_hit_that_took_nothing_has_no_strength()
        {
            Assert.AreEqual(0f, DamageVignette.StrengthOf(0, 100), 0f);
            Assert.AreEqual(0f, DamageVignette.StrengthOf(-5, 100), 0f);
            Assert.AreEqual(0f, DamageVignette.StrengthOf(10, 0), 0f);
        }

        [Test]
        public void Any_damaging_hit_reads_at_least_the_minimum_and_the_whole_health_reads_full()
        {
            Assert.AreEqual(0.35f, DamageVignette.StrengthOf(1, int.MaxValue), 0.001f);
            Assert.AreEqual(1f, DamageVignette.StrengthOf(100, 100), 0.001f);
            Assert.AreEqual(1f, DamageVignette.StrengthOf(250, 100), 0.001f);
        }

        [Test]
        public void Strength_grows_with_the_share_of_health_taken()
        {
            Assert.Greater(DamageVignette.StrengthOf(50, 100), DamageVignette.StrengthOf(10, 100));
            Assert.AreEqual(0.35f + 0.65f * 0.5f, DamageVignette.StrengthOf(50, 100), 0.001f);
        }

        [Test]
        public void The_limits_can_be_tuned_and_odd_ones_are_made_safe()
        {
            Assert.AreEqual(0.2f, DamageVignette.StrengthOf(1, int.MaxValue, 0.2f, 0.8f), 0.001f);
            Assert.AreEqual(0.8f, DamageVignette.StrengthOf(100, 100, 0.2f, 0.8f), 0.001f);
            Assert.AreEqual(0.5f, DamageVignette.StrengthOf(100, 100, 0.5f, 0.1f), 0.001f, "max below min is raised to min");
            Assert.AreEqual(1f, DamageVignette.StrengthOf(100, 100, float.NaN, float.NaN), 0.001f, "NaN max falls back to full");
        }

        // --- Rise, fade and stacking ---

        [Test]
        public void A_new_vignette_shows_nothing()
        {
            var vignette = new DamageVignette(0.6f);

            Assert.AreEqual(0f, vignette.Intensity, 0f);
            Assert.IsFalse(vignette.Active);
        }

        [Test]
        public void A_hit_rises_at_once()
        {
            var vignette = new DamageVignette(0.6f);

            vignette.Add(0.7f, 0f);

            Assert.AreEqual(0.7f, vignette.Intensity, 0.001f);
            Assert.IsTrue(vignette.Active);
        }

        [Test]
        public void The_ink_eases_out_and_is_gone_after_the_lifetime()
        {
            var vignette = new DamageVignette(1f);
            vignette.Add(1f, 0f);

            vignette.Step(0.5f);
            Assert.AreEqual(0.25f, vignette.Intensity, 0.001f, "(1 - t)^2 at half the lifetime");

            vignette.Step(0.5f);
            Assert.AreEqual(0f, vignette.Intensity, 0f);
            Assert.IsFalse(vignette.Active);
        }

        [Test]
        public void Hits_stack_on_what_is_still_showing_and_clamp_at_one()
        {
            var vignette = new DamageVignette(1f);
            vignette.Add(0.4f, 0f);
            vignette.Step(0.5f);
            var before = vignette.Intensity;

            vignette.Add(0.3f, 0f);

            Assert.AreEqual(before + 0.3f, vignette.Intensity, 0.001f);

            vignette.Add(1f, 0f);
            Assert.AreEqual(1f, vignette.Intensity, 0f);
        }

        [Test]
        public void A_stacked_hit_restarts_the_fade()
        {
            var vignette = new DamageVignette(1f);
            vignette.Add(0.5f, 0f);
            vignette.Step(0.9f);

            vignette.Add(0.5f, 0f);
            vignette.Step(0.5f);

            Assert.Greater(vignette.Intensity, 0.1f, "a fresh fade, not the old nearly spent one");
        }

        [Test]
        public void A_hit_with_no_strength_changes_nothing()
        {
            var vignette = new DamageVignette(1f);

            vignette.Add(0f, 90f);
            vignette.Add(float.NaN, 90f);
            vignette.Add(-1f, 90f);

            Assert.IsFalse(vignette.Active);
            Assert.AreEqual(0f, vignette.Angle, 0f);
        }

        [Test]
        public void A_bad_time_step_is_ignored()
        {
            var vignette = new DamageVignette(1f);
            vignette.Add(1f, 0f);

            vignette.Step(float.NaN);
            vignette.Step(-1f);

            Assert.AreEqual(1f, vignette.Intensity, 0f);
        }

        [Test]
        public void A_zero_lifetime_is_made_safe()
        {
            var vignette = new DamageVignette(0f);
            vignette.Add(1f, 0f);

            vignette.Step(0.1f);

            Assert.AreEqual(0f, vignette.Intensity, 0f);
        }

        // --- Direction ---

        [Test]
        public void The_angle_is_the_one_of_the_latest_hit()
        {
            var vignette = new DamageVignette(1f);

            vignette.Add(0.5f, 90f);
            Assert.AreEqual(90f, vignette.Angle, 0.001f);

            vignette.Add(0.2f, 270f);
            Assert.AreEqual(270f, vignette.Angle, 0.001f);
        }

        [Test]
        public void The_angle_is_kept_while_the_ink_fades()
        {
            var vignette = new DamageVignette(1f);
            vignette.Add(0.5f, 135f);

            vignette.Step(0.4f);

            Assert.AreEqual(135f, vignette.Angle, 0.001f);
        }

        // --- Clear ---

        [Test]
        public void Clear_drops_the_ink_at_once()
        {
            var vignette = new DamageVignette(1f);
            vignette.Add(1f, 45f);

            vignette.Clear();

            Assert.AreEqual(0f, vignette.Intensity, 0f);
            Assert.IsFalse(vignette.Active);
        }
    }
}

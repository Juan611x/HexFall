using HexFall.Player.Locomotion;
using HexFall.Player.Server;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // The height of the cut line while the wizard materializes from the respawn circle: pure and clock-free.
    // Heights are relative to the wizard's feet; pixels above the cut are hidden.
    public class RiseDissolveTests
    {
        [Test]
        public void The_cut_starts_below_the_feet()
        {
            Assert.Less(RiseDissolve.CutHeight(0f), 0f);
        }

        [Test]
        public void The_cut_ends_above_the_head_even_counting_the_glowing_edge()
        {
            var edge = RiseDissolve.EdgeWidth;
            var end = RiseDissolve.CutHeight(0.999f);

            Assert.GreaterOrEqual(end - edge, RiseDissolve.BodyHeight, "the whole edge band must have left the head");
        }

        [Test]
        public void The_cut_rises_with_the_progress()
        {
            var previous = RiseDissolve.CutHeight(0f);
            for (var p = 0.1f; p < 1f; p += 0.1f)
            {
                var height = RiseDissolve.CutHeight(p);
                Assert.Greater(height, previous, "at progress " + p);
                previous = height;
            }
        }

        [Test]
        public void Progress_is_clamped_below_zero()
        {
            Assert.AreEqual(RiseDissolve.CutHeight(0f), RiseDissolve.CutHeight(-3f));
        }

        [Test]
        public void A_finished_rise_is_fully_visible()
        {
            Assert.AreEqual(RiseDissolve.Visible, RiseDissolve.CutHeight(1f));
            Assert.AreEqual(RiseDissolve.Visible, RiseDissolve.CutHeight(7f));
        }

        [Test]
        public void The_fully_visible_cut_is_far_above_any_body()
        {
            Assert.Greater(RiseDissolve.Visible, 1000f);
        }

        [Test]
        public void Invalid_progress_leaves_the_body_visible()
        {
            Assert.AreEqual(RiseDissolve.Visible, RiseDissolve.CutHeight(float.NaN));
            Assert.AreEqual(RiseDissolve.Visible, RiseDissolve.CutHeight(float.PositiveInfinity));
        }

        [Test]
        public void A_new_dissolve_is_inactive_and_fully_visible()
        {
            var dissolve = new RiseDissolve(1.4f);

            Assert.IsFalse(dissolve.Active);
            Assert.AreEqual(RiseDissolve.Visible, dissolve.Cut);
        }

        [Test]
        public void Rising_starts_hidden_below_the_feet()
        {
            var dissolve = new RiseDissolve(1.4f);

            dissolve.SetRising(true);

            Assert.IsTrue(dissolve.Active);
            Assert.AreEqual(RiseDissolve.CutHeight(0f), dissolve.Cut);
        }

        [Test]
        public void Time_moves_the_cut_up_over_the_duration()
        {
            var dissolve = new RiseDissolve(2f);
            dissolve.SetRising(true);

            dissolve.Tick(1f);

            Assert.AreEqual(0.5f, dissolve.Progress, 1e-5f);
            Assert.AreEqual(RiseDissolve.CutHeight(0.5f), dissolve.Cut, 1e-5f);
        }

        [Test]
        public void Reaching_the_duration_shows_the_whole_body_while_the_window_is_still_open()
        {
            var dissolve = new RiseDissolve(1f);
            dissolve.SetRising(true);

            dissolve.Tick(5f);

            Assert.AreEqual(1f, dissolve.Progress);
            Assert.AreEqual(RiseDissolve.Visible, dissolve.Cut);
        }

        [Test]
        public void The_server_ending_the_rise_restores_the_body_at_once()
        {
            var dissolve = new RiseDissolve(2f);
            dissolve.SetRising(true);
            dissolve.Tick(0.5f);

            dissolve.SetRising(false);

            Assert.IsFalse(dissolve.Active);
            Assert.AreEqual(RiseDissolve.Visible, dissolve.Cut);
        }

        [Test]
        public void Time_outside_a_rise_or_going_backwards_counts_for_nothing()
        {
            var dissolve = new RiseDissolve(2f);
            dissolve.Tick(1f);
            dissolve.SetRising(true);
            dissolve.Tick(-1f);

            Assert.AreEqual(0f, dissolve.Progress);
        }

        [Test]
        public void Repeating_the_rising_value_does_not_restart_the_rise()
        {
            var dissolve = new RiseDissolve(2f);
            dissolve.SetRising(true);
            dissolve.Tick(1f);

            dissolve.SetRising(true);

            Assert.AreEqual(0.5f, dissolve.Progress, 1e-5f);
        }

        [Test]
        public void A_second_rise_starts_again_from_the_bottom()
        {
            var dissolve = new RiseDissolve(1f);
            dissolve.SetRising(true);
            dissolve.Tick(1f);
            dissolve.SetRising(false);

            dissolve.SetRising(true);

            Assert.AreEqual(0f, dissolve.Progress);
            Assert.AreEqual(RiseDissolve.CutHeight(0f), dissolve.Cut);
        }

        [Test]
        public void A_non_positive_or_invalid_duration_never_hides_the_body()
        {
            foreach (var duration in new[] { 0f, -1f, float.NaN })
            {
                var dissolve = new RiseDissolve(duration);
                dissolve.SetRising(true);
                Assert.AreEqual(RiseDissolve.Visible, dissolve.Cut, "duration " + duration);
            }
        }

        [Test]
        public void The_default_duration_is_what_the_animation_needs_inside_the_rising_window()
        {
            RiseAnimation.Fit(RiseAnimation.DefaultHoldSeconds, RiseAnimation.DefaultStandUpFadeSeconds,
                RespawnRiseWindow.DefaultSeconds, out var hold, out var fade);

            Assert.AreEqual(hold + fade, RiseDissolve.DefaultSeconds, 1e-5f);
            Assert.LessOrEqual(RiseDissolve.DefaultSeconds, RespawnRiseWindow.DefaultSeconds);
        }
    }
}

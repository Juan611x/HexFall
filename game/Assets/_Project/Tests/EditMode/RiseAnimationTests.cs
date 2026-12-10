using HexFall.Player.Locomotion;
using HexFall.Player.Server;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // The rise from the respawn circle as the animator bridge sees it: crouched while the circle grows, then a
    // slow cross-fade to standing, finished by the time the rising window ends.
    public class RiseAnimationTests
    {
        private const float Hold = 0.5f;

        [Test]
        public void A_new_animation_is_idle()
        {
            var rise = new RiseAnimation(Hold);

            Assert.IsFalse(rise.Active);
            Assert.IsFalse(rise.Crouched);
        }

        [Test]
        public void Rising_starting_crouches_the_player()
        {
            var rise = new RiseAnimation(Hold);

            Assert.AreEqual(RiseCue.Crouch, rise.SetRising(true));
            Assert.IsTrue(rise.Active);
            Assert.IsTrue(rise.Crouched);
        }

        [Test]
        public void Repeating_the_same_rising_value_gives_no_cue()
        {
            var rise = new RiseAnimation(Hold);
            rise.SetRising(true);

            Assert.AreEqual(RiseCue.None, rise.SetRising(true));
            Assert.AreEqual(RiseCue.None, new RiseAnimation(Hold).SetRising(false));
        }

        [Test]
        public void The_player_stays_crouched_until_the_hold_has_passed()
        {
            var rise = new RiseAnimation(Hold);
            rise.SetRising(true);

            Assert.AreEqual(RiseCue.None, rise.Tick(0.3f));
            Assert.IsTrue(rise.Crouched);
        }

        [Test]
        public void The_player_stands_up_once_when_the_hold_has_passed()
        {
            var rise = new RiseAnimation(Hold);
            rise.SetRising(true);
            rise.Tick(0.3f);

            Assert.AreEqual(RiseCue.StandUp, rise.Tick(0.3f));
            Assert.IsFalse(rise.Crouched);
            Assert.IsTrue(rise.Active, "still rising: locomotion changes stay held back during the stand-up fade");
            Assert.AreEqual(RiseCue.None, rise.Tick(1f));
        }

        [Test]
        public void Rising_ending_while_still_crouched_stands_up_at_once()
        {
            var rise = new RiseAnimation(Hold);
            rise.SetRising(true);
            rise.Tick(0.1f);

            Assert.AreEqual(RiseCue.StandUp, rise.SetRising(false));
            Assert.IsFalse(rise.Active);
            Assert.IsFalse(rise.Crouched);
        }

        [Test]
        public void Rising_ending_after_the_stand_up_began_gives_no_further_cue()
        {
            var rise = new RiseAnimation(Hold);
            rise.SetRising(true);
            rise.Tick(Hold);

            Assert.AreEqual(RiseCue.None, rise.SetRising(false));
            Assert.IsFalse(rise.Active);
        }

        [Test]
        public void A_second_rise_crouches_again()
        {
            var rise = new RiseAnimation(Hold);
            rise.SetRising(true);
            rise.Tick(Hold);
            rise.SetRising(false);

            Assert.AreEqual(RiseCue.Crouch, rise.SetRising(true));
            Assert.IsTrue(rise.Crouched);
            Assert.AreEqual(RiseCue.None, rise.Tick(0.2f), "the hold restarts");
        }

        [Test]
        public void Time_that_passes_while_not_rising_is_ignored()
        {
            var rise = new RiseAnimation(Hold);

            Assert.AreEqual(RiseCue.None, rise.Tick(5f));
            rise.SetRising(true);
            Assert.AreEqual(RiseCue.None, rise.Tick(0.2f));
        }

        [Test]
        public void A_negative_step_does_not_shorten_the_hold()
        {
            var rise = new RiseAnimation(Hold);
            rise.SetRising(true);
            rise.Tick(0.4f);
            rise.Tick(-5f);

            Assert.AreEqual(RiseCue.StandUp, rise.Tick(0.1f));
        }

        [Test]
        public void A_non_positive_hold_stands_up_on_the_first_step()
        {
            var rise = new RiseAnimation(-1f);
            rise.SetRising(true);

            Assert.AreEqual(RiseCue.StandUp, rise.Tick(0f));
        }

        [Test]
        public void The_defaults_leave_the_player_standing_before_the_rising_window_ends()
        {
            var finishesAt = RiseAnimation.DefaultHoldSeconds + RiseAnimation.DefaultStandUpFadeSeconds;

            Assert.Greater(RiseAnimation.DefaultStandUpFadeSeconds, 0.5f, "long enough to read as standing up");
            Assert.LessOrEqual(finishesAt, RespawnRiseWindow.DefaultSeconds);
        }

        [Test]
        public void The_rise_key_beats_every_locomotion_key_while_crouched()
        {
            foreach (var key in new[] { AnimatorStateSelector.Locomotion, AnimatorStateSelector.JumpStart, AnimatorStateSelector.InAir, AnimatorStateSelector.JumpLand, AnimatorStateSelector.Crouch, AnimatorStateSelector.Slide, AnimatorStateSelector.Climb, AnimatorStateSelector.Hop, AnimatorStateSelector.HopLand })
                Assert.AreEqual(AnimatorStateSelector.Rise, AnimatorStateSelector.WhileRising(true, key), key);
        }

        [Test]
        public void The_locomotion_key_is_kept_when_not_rising()
        {
            Assert.AreEqual(AnimatorStateSelector.Slide, AnimatorStateSelector.WhileRising(false, AnimatorStateSelector.Slide));
        }

        [Test]
        public void Fit_keeps_tunables_that_already_fit_the_window()
        {
            RiseAnimation.Fit(0.5f, 0.9f, 1.5f, out var hold, out var fade);

            Assert.AreEqual(0.5f, hold, 1e-6f);
            Assert.AreEqual(0.9f, fade, 1e-6f);
        }

        [Test]
        public void Fit_turns_negative_tunables_into_zero()
        {
            RiseAnimation.Fit(-1f, -2f, 1.5f, out var hold, out var fade);

            Assert.AreEqual(0f, hold);
            Assert.AreEqual(0f, fade);
        }

        [Test]
        public void Fit_shortens_the_fade_when_hold_plus_fade_outlast_the_window()
        {
            RiseAnimation.Fit(0.5f, 5f, 1.5f, out var hold, out var fade);

            Assert.AreEqual(0.5f, hold, 1e-6f);
            Assert.AreEqual(1f, fade, 1e-6f);
        }

        [Test]
        public void Fit_cuts_a_hold_longer_than_the_window_and_leaves_no_fade()
        {
            RiseAnimation.Fit(9f, 0.9f, 1.5f, out var hold, out var fade);

            Assert.AreEqual(1.5f, hold, 1e-6f);
            Assert.AreEqual(0f, fade);
        }

        [Test]
        public void Fit_with_no_window_zeroes_both()
        {
            RiseAnimation.Fit(0.5f, 0.9f, -1f, out var hold, out var fade);

            Assert.AreEqual(0f, hold);
            Assert.AreEqual(0f, fade);
        }
    }
}

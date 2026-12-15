using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // The portrait shows the hit pose for a moment after each health drop; heals and the first status are not hits.
    public class PortraitHitTimerTests
    {
        [Test]
        public void The_first_observation_is_idle_even_below_full_health()
        {
            var timer = new PortraitHitTimer();
            timer.Observe(40, 0f);
            Assert.AreEqual(PortraitPose.Idle, timer.PoseAt(0f));
        }

        [Test]
        public void A_health_drop_shows_the_hit_pose_until_the_duration_passes()
        {
            var timer = new PortraitHitTimer(0.4f);
            timer.Observe(100, 0f);
            timer.Observe(80, 1f);
            Assert.AreEqual(PortraitPose.Hit, timer.PoseAt(1f));
            Assert.AreEqual(PortraitPose.Hit, timer.PoseAt(1.39f));
            Assert.AreEqual(PortraitPose.Idle, timer.PoseAt(1.5f));
        }

        [Test]
        public void The_pose_is_idle_at_exactly_the_duration()
        {
            var timer = new PortraitHitTimer(0.4f);
            timer.Observe(100, 0f);
            timer.Observe(90, 2f);
            Assert.AreEqual(PortraitPose.Idle, timer.PoseAt(2.4f));
        }

        [Test]
        public void A_heal_or_an_unchanged_health_is_not_a_hit()
        {
            var timer = new PortraitHitTimer();
            timer.Observe(50, 0f);
            timer.Observe(70, 1f);
            Assert.AreEqual(PortraitPose.Idle, timer.PoseAt(1f));
            timer.Observe(70, 2f);
            Assert.AreEqual(PortraitPose.Idle, timer.PoseAt(2f));
        }

        [Test]
        public void A_second_drop_restarts_the_hit_pose()
        {
            var timer = new PortraitHitTimer(0.4f);
            timer.Observe(100, 0f);
            timer.Observe(90, 1f);
            timer.Observe(80, 1.3f);
            Assert.AreEqual(PortraitPose.Hit, timer.PoseAt(1.6f), "the first hit would have ended at 1.4");
            Assert.AreEqual(PortraitPose.Idle, timer.PoseAt(1.7f));
        }

        [Test]
        public void A_heal_does_not_cancel_a_running_hit()
        {
            var timer = new PortraitHitTimer(0.4f);
            timer.Observe(100, 0f);
            timer.Observe(90, 1f);
            timer.Observe(95, 1.1f);
            Assert.AreEqual(PortraitPose.Hit, timer.PoseAt(1.2f));
        }

        [Test]
        public void After_a_reset_the_next_observation_is_a_new_baseline_not_a_hit()
        {
            var timer = new PortraitHitTimer();
            timer.Observe(100, 0f);
            timer.Reset();
            timer.Observe(40, 1f);
            Assert.AreEqual(PortraitPose.Idle, timer.PoseAt(1f));
        }

        [Test]
        public void A_reset_ends_a_running_hit()
        {
            var timer = new PortraitHitTimer(0.4f);
            timer.Observe(100, 0f);
            timer.Observe(90, 1f);
            timer.Reset();
            Assert.AreEqual(PortraitPose.Idle, timer.PoseAt(1.1f));
        }

        [Test]
        public void The_default_duration_is_three_quarters_of_a_second()
        {
            var timer = new PortraitHitTimer();
            timer.Observe(100, 0f);
            timer.Observe(10, 5f);
            Assert.AreEqual(PortraitPose.Hit, timer.PoseAt(5.74f));
            Assert.AreEqual(PortraitPose.Idle, timer.PoseAt(5.75f));
        }

        [Test]
        public void Observe_reports_a_hit_only_for_a_health_drop()
        {
            var timer = new PortraitHitTimer();
            Assert.IsFalse(timer.Observe(100, 0f), "baseline");
            Assert.IsFalse(timer.Observe(100, 1f), "unchanged");
            Assert.IsTrue(timer.Observe(80, 2f), "drop");
            Assert.IsFalse(timer.Observe(90, 3f), "heal");
        }
    }
}

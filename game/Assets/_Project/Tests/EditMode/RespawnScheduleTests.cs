using HexFall.Player.Server;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class RespawnScheduleTests
    {
        [Test]
        public void A_timer_that_was_never_started_is_not_pending_and_never_due()
        {
            var timer = new RespawnSchedule();

            Assert.IsFalse(timer.IsPending);
            Assert.IsFalse(timer.IsDue(1000f));
        }

        [Test]
        public void It_is_due_once_the_delay_has_passed_and_not_before()
        {
            var timer = new RespawnSchedule();
            timer.Start(10f, 3f);

            Assert.IsTrue(timer.IsPending);
            Assert.IsFalse(timer.IsDue(12.99f));
            Assert.IsTrue(timer.IsDue(13f));
            Assert.IsTrue(timer.IsDue(20f));
        }

        [Test]
        public void Starting_again_while_pending_does_not_postpone_the_respawn()
        {
            var timer = new RespawnSchedule();
            timer.Start(10f, 3f);
            timer.Start(12f, 3f);

            Assert.IsTrue(timer.IsDue(13f));
        }

        [Test]
        public void Clearing_ends_the_wait_and_it_can_be_started_afresh()
        {
            var timer = new RespawnSchedule();
            timer.Start(10f, 3f);
            timer.Clear();

            Assert.IsFalse(timer.IsPending);
            Assert.IsFalse(timer.IsDue(100f));

            timer.Start(50f, 1f);
            Assert.IsFalse(timer.IsDue(50.5f));
            Assert.IsTrue(timer.IsDue(51f));
        }

        [Test]
        public void Remaining_counts_down_and_stops_at_zero()
        {
            var timer = new RespawnSchedule();
            timer.Start(10f, 3f);

            Assert.AreEqual(3f, timer.Remaining(10f), 1e-4f);
            Assert.AreEqual(1f, timer.Remaining(12f), 1e-4f);
            Assert.AreEqual(0f, timer.Remaining(99f), 1e-4f);
        }

        [Test]
        public void A_negative_delay_means_immediately()
        {
            var timer = new RespawnSchedule();
            timer.Start(10f, -5f);

            Assert.IsTrue(timer.IsDue(10f));
        }
    }
}

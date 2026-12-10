using HexFall.Player.Server;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // The span after a respawn during which the player rises from the circle: clock-free, every call takes the server time.
    public class RespawnRiseWindowTests
    {
        [Test]
        public void A_window_that_was_never_started_is_not_rising_and_has_no_progress()
        {
            var window = new RespawnRiseWindow();

            Assert.IsFalse(window.IsActive);
            Assert.IsFalse(window.IsRising(1000f));
            Assert.IsFalse(window.IsDone(1000f));
            Assert.AreEqual(0f, window.Progress(1000f));
        }

        [Test]
        public void It_is_rising_from_the_start_until_the_duration_has_passed()
        {
            var window = new RespawnRiseWindow();
            window.Start(10f, 1.5f);

            Assert.IsTrue(window.IsActive);
            Assert.IsTrue(window.IsRising(10f));
            Assert.IsTrue(window.IsRising(11.49f));
            Assert.IsFalse(window.IsRising(11.5f));
            Assert.IsFalse(window.IsRising(20f));
        }

        [Test]
        public void It_is_done_exactly_when_it_stops_rising()
        {
            var window = new RespawnRiseWindow();
            window.Start(10f, 1.5f);

            Assert.IsFalse(window.IsDone(11.49f));
            Assert.IsTrue(window.IsDone(11.5f));
            Assert.IsTrue(window.IsDone(30f));
        }

        [Test]
        public void Progress_runs_from_zero_to_one_and_stays_clamped()
        {
            var window = new RespawnRiseWindow();
            window.Start(10f, 2f);

            Assert.AreEqual(0f, window.Progress(9f), 1e-5f);
            Assert.AreEqual(0f, window.Progress(10f), 1e-5f);
            Assert.AreEqual(0.5f, window.Progress(11f), 1e-5f);
            Assert.AreEqual(1f, window.Progress(12f), 1e-5f);
            Assert.AreEqual(1f, window.Progress(50f), 1e-5f);
        }

        [Test]
        public void A_non_positive_duration_starts_no_window()
        {
            foreach (var duration in new[] { 0f, -1f })
            {
                var window = new RespawnRiseWindow();
                window.Start(10f, duration);

                Assert.IsFalse(window.IsActive);
                Assert.IsFalse(window.IsRising(10f));
                Assert.AreEqual(0f, window.Progress(10f));
            }
        }

        [Test]
        public void Clear_ends_the_window_at_once()
        {
            var window = new RespawnRiseWindow();
            window.Start(10f, 2f);
            window.Clear();

            Assert.IsFalse(window.IsActive);
            Assert.IsFalse(window.IsRising(10.5f));
            Assert.IsFalse(window.IsDone(10.5f));
        }

        [Test]
        public void Starting_again_after_it_finished_opens_a_new_window()
        {
            var window = new RespawnRiseWindow();
            window.Start(10f, 1f);
            Assert.IsTrue(window.IsDone(15f));

            window.Start(20f, 1f);
            Assert.IsFalse(window.IsDone(20.5f));
            Assert.IsTrue(window.IsRising(20.5f));
        }

        [Test]
        public void The_default_duration_covers_the_circle_growth_and_leaves_time_to_stand_up()
        {
            Assert.GreaterOrEqual(RespawnRiseWindow.DefaultSeconds, 0.5f + 0.5f);
        }
    }
}

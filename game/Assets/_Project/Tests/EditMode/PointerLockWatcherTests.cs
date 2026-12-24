using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class PointerLockWatcherTests
    {
        private readonly PointerLockWatcher _watcher = new PointerLockWatcher();

        private bool Held(float seconds) => _watcher.Tick(true, true, seconds);

        private bool Lost() => _watcher.Tick(true, false, 0.25f);

        [Test]
        public void A_lock_held_for_half_a_second_and_dropped_is_reported_once()
        {
            Assert.IsFalse(Held(0.25f));
            Assert.IsFalse(Held(0.25f));

            Assert.IsTrue(Lost());
            Assert.IsFalse(Lost());
        }

        // A browser can report the lock and refuse it a moment later.
        [Test]
        public void A_refused_lock_is_not_reported()
        {
            Held(0.25f);

            Assert.IsFalse(Lost());
        }

        [Test]
        public void The_half_second_has_to_be_continuous()
        {
            Held(0.25f);
            Lost();
            Held(0.25f);

            Assert.IsFalse(Lost());
        }

        [Test]
        public void A_release_the_game_asked_for_is_silent_and_disarms()
        {
            Held(1f);

            Assert.IsFalse(_watcher.Tick(false, false, 0.25f));
            Assert.IsFalse(Lost());
        }

        [Test]
        public void It_arms_again_after_a_report()
        {
            Held(1f);
            Assert.IsTrue(Lost());
            Held(1f);

            Assert.IsTrue(Lost());
        }
    }
}

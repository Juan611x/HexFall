using HexFall.Player;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // The hit shell's clock: the shell spreads out from the hit point, holds, then fades; and which pool slot
    // a new hit takes (a free one first, else the oldest).
    public class HitShellTimelineTests
    {
        private static HitShellTimeline Make() => new HitShellTimeline(0.2f, 0.3f, 0.5f);

        [Test]
        public void Total_is_the_sum_of_the_three_phases()
        {
            Assert.AreEqual(1f, Make().TotalSeconds, 1e-6f);
        }

        [Test]
        public void Progress_grows_from_zero_to_one_while_spreading_and_stays_there()
        {
            var t = Make();
            Assert.AreEqual(0f, t.Progress(0f), 1e-6f);
            Assert.AreEqual(0.5f, t.Progress(0.1f), 1e-6f, "smoothstep midpoint");
            Assert.AreEqual(1f, t.Progress(0.2f), 1e-6f);
            Assert.AreEqual(1f, t.Progress(5f), 1e-6f);
        }

        [Test]
        public void Progress_is_monotonic_and_smooth_at_the_ends()
        {
            var t = Make();
            var last = 0f;
            for (var e = 0f; e <= 0.2f; e += 0.01f)
            {
                var p = t.Progress(e);
                Assert.GreaterOrEqual(p, last - 1e-6f);
                last = p;
            }
            Assert.Less(t.Progress(0.01f), 0.01f, "eases in");
            Assert.Greater(t.Progress(0.19f), 0.99f, "eases out");
        }

        [Test]
        public void Fade_is_one_until_the_hold_ends_then_falls_to_zero()
        {
            var t = Make();
            Assert.AreEqual(1f, t.Fade(0f), 1e-6f);
            Assert.AreEqual(1f, t.Fade(0.5f), 1e-6f);
            Assert.AreEqual(0.5f, t.Fade(0.75f), 1e-6f);
            Assert.AreEqual(0f, t.Fade(1f), 1e-6f);
            Assert.AreEqual(0f, t.Fade(9f), 1e-6f);
        }

        [Test]
        public void IsDone_only_once_the_fade_has_finished()
        {
            var t = Make();
            Assert.IsFalse(t.IsDone(0f));
            Assert.IsFalse(t.IsDone(0.99f));
            Assert.IsTrue(t.IsDone(1f));
            Assert.IsTrue(t.IsDone(2f));
        }

        [Test]
        public void Negative_or_nan_elapsed_is_not_started()
        {
            var t = Make();
            foreach (var e in new[] { -1f, float.NaN })
            {
                Assert.AreEqual(0f, t.Progress(e));
                Assert.AreEqual(0f, t.Fade(e));
                Assert.IsFalse(t.IsDone(e));
            }
        }

        [Test]
        public void Zero_durations_jump_straight_to_their_end_state()
        {
            var t = new HitShellTimeline(0f, 0f, 0f);
            Assert.AreEqual(1f, t.Progress(0f));
            Assert.AreEqual(0f, t.Fade(0f));
            Assert.IsTrue(t.IsDone(0f));
        }

        [Test]
        public void Invalid_durations_are_rejected()
        {
            foreach (var bad in new[] { -0.1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                Assert.Throws<System.ArgumentOutOfRangeException>(() => new HitShellTimeline(bad, 0.1f, 0.1f));
                Assert.Throws<System.ArgumentOutOfRangeException>(() => new HitShellTimeline(0.1f, bad, 0.1f));
                Assert.Throws<System.ArgumentOutOfRangeException>(() => new HitShellTimeline(0.1f, 0.1f, bad));
            }
        }

        [Test]
        public void PickSlot_takes_the_first_free_slot()
        {
            var busy = new[] { true, false, false };
            var started = new[] { 1f, 0f, 0f };
            Assert.AreEqual(1, HitShellTimeline.PickSlot(busy, started));
        }

        [Test]
        public void PickSlot_reuses_the_oldest_when_all_are_busy()
        {
            var busy = new[] { true, true, true };
            var started = new[] { 5f, 2f, 7f };
            Assert.AreEqual(1, HitShellTimeline.PickSlot(busy, started));
        }

        [Test]
        public void PickSlot_is_minus_one_without_slots()
        {
            Assert.AreEqual(-1, HitShellTimeline.PickSlot(new bool[0], new float[0]));
        }
    }
}

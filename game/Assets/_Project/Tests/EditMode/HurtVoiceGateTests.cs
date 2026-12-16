using HexFall.Player;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class HurtVoiceGateTests
    {
        [Test]
        public void The_first_damaging_hit_plays_the_first_clip()
        {
            var gate = new HurtVoiceGate(0.5f, 2);
            Assert.AreEqual(0, gate.OnHit(10, 0f));
        }

        [Test]
        public void A_hit_that_dealt_nothing_is_silent_and_leaves_the_window_alone()
        {
            var gate = new HurtVoiceGate(0.5f, 2);
            Assert.AreEqual(-1, gate.OnHit(0, 0f));
            // The absorbed hit did not open a window, so the first real hit still plays.
            Assert.AreEqual(0, gate.OnHit(10, 0.1f));
        }

        [Test]
        public void A_negative_taken_counts_as_nothing()
        {
            var gate = new HurtVoiceGate(0.5f, 2);
            Assert.AreEqual(-1, gate.OnHit(-5, 0f));
            Assert.AreEqual(0, gate.OnHit(10, 0.1f));
        }

        [Test]
        public void An_absorbed_hit_does_not_extend_the_quiet_window()
        {
            var gate = new HurtVoiceGate(0.5f, 2);
            gate.OnHit(10, 0f);
            gate.OnHit(0, 0.4f);
            // 0.6 s after the damaging hit: the absorbed one at 0.4 s did not restart the window.
            Assert.AreEqual(1, gate.OnHit(10, 0.6f));
        }

        [Test]
        public void A_hit_inside_the_quiet_window_is_silent()
        {
            var gate = new HurtVoiceGate(0.5f, 2);
            gate.OnHit(10, 0f);
            Assert.AreEqual(-1, gate.OnHit(10, 0.2f));
        }

        [Test]
        public void A_hit_after_the_quiet_window_plays_again()
        {
            var gate = new HurtVoiceGate(0.5f, 2);
            gate.OnHit(10, 0f);
            Assert.AreEqual(1, gate.OnHit(10, 0.5f), "exactly quietSeconds later counts as quiet");
        }

        [Test]
        public void A_silent_hit_still_restarts_the_window()
        {
            var gate = new HurtVoiceGate(0.5f, 2);
            gate.OnHit(10, 0f);
            gate.OnHit(10, 0.4f);
            // 0.6 s after the first hit but only 0.2 s after the last one.
            Assert.AreEqual(-1, gate.OnHit(10, 0.6f));
        }

        [Test]
        public void A_rock_volley_of_three_grunts_once()
        {
            var gate = new HurtVoiceGate(0.5f, 2);
            Assert.AreEqual(0, gate.OnHit(8, 1.00f));
            Assert.AreEqual(-1, gate.OnHit(8, 1.08f));
            Assert.AreEqual(-1, gate.OnHit(8, 1.16f));
        }

        [Test]
        public void A_water_beam_grunts_once_for_its_whole_duration()
        {
            var gate = new HurtVoiceGate(0.5f, 2);
            var played = 0;
            // 1.5 s beam, a tick every 0.1 s.
            for (var tick = 0; tick < 15; tick++)
            {
                if (gate.OnHit(2, 3f + tick * 0.1f) >= 0) played++;
            }
            Assert.AreEqual(1, played);
        }

        [Test]
        public void A_second_burst_after_a_quiet_gap_grunts_again()
        {
            var gate = new HurtVoiceGate(0.5f, 2);
            var played = 0;
            for (var tick = 0; tick < 15; tick++)
            {
                if (gate.OnHit(2, tick * 0.1f) >= 0) played++;
            }
            // The last tick was at 1.4 s; the next burst starts 2 s later.
            for (var tick = 0; tick < 15; tick++)
            {
                if (gate.OnHit(2, 3.4f + tick * 0.1f) >= 0) played++;
            }
            Assert.AreEqual(2, played);
        }

        [Test]
        public void The_same_clip_never_plays_twice_in_a_row()
        {
            var gate = new HurtVoiceGate(0.5f, 2);
            Assert.AreEqual(0, gate.OnHit(10, 0f));
            Assert.AreEqual(1, gate.OnHit(10, 1f));
            Assert.AreEqual(0, gate.OnHit(10, 2f));
            Assert.AreEqual(1, gate.OnHit(10, 3f));
        }

        [Test]
        public void A_silent_hit_does_not_advance_the_alternation()
        {
            var gate = new HurtVoiceGate(0.5f, 2);
            Assert.AreEqual(0, gate.OnHit(10, 0f));
            Assert.AreEqual(-1, gate.OnHit(10, 0.1f));
            Assert.AreEqual(1, gate.OnHit(10, 1f));
        }

        [Test]
        public void Three_clips_cycle_in_order()
        {
            var gate = new HurtVoiceGate(0.5f, 3);
            Assert.AreEqual(0, gate.OnHit(10, 0f));
            Assert.AreEqual(1, gate.OnHit(10, 1f));
            Assert.AreEqual(2, gate.OnHit(10, 2f));
            Assert.AreEqual(0, gate.OnHit(10, 3f));
        }

        [Test]
        public void A_single_clip_always_plays_that_clip()
        {
            var gate = new HurtVoiceGate(0.5f, 1);
            Assert.AreEqual(0, gate.OnHit(10, 0f));
            Assert.AreEqual(0, gate.OnHit(10, 1f));
        }

        [Test]
        public void Without_clips_the_gate_is_always_silent_but_still_tracks_the_window()
        {
            var gate = new HurtVoiceGate(0.5f, 0);
            Assert.AreEqual(-1, gate.OnHit(10, 0f));
            Assert.AreEqual(-1, gate.OnHit(10, 1f));
        }

        [Test]
        public void A_negative_clip_count_is_treated_as_none()
        {
            var gate = new HurtVoiceGate(0.5f, -3);
            Assert.AreEqual(-1, gate.OnHit(10, 0f));
        }

        [TestCase(-1f)]
        [TestCase(float.NaN)]
        public void An_odd_quiet_time_is_treated_as_zero_so_every_damaging_hit_plays(float quiet)
        {
            var gate = new HurtVoiceGate(quiet, 2);
            Assert.AreEqual(0, gate.OnHit(10, 0f));
            Assert.AreEqual(1, gate.OnHit(10, 0f));
        }
    }
}

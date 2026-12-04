using HexFall.Net;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // The server's combat time base: seconds since the first reading, as a float, so the float domain
    // (ServerCombatant, SpellCaster) never sees the huge raw server time of a long-running process.
    public class CombatClockTests
    {
        [TearDown]
        public void TearDown()
        {
            while (CombatClock.Users > 0) CombatClock.Release();
        }

        [Test]
        public void The_first_reading_is_time_zero_and_later_ones_count_from_it()
        {
            var clock = new CombatClock();
            Assert.AreEqual(0f, clock.Now(5000.25));
            Assert.AreEqual(1.5f, clock.Now(5001.75), 1e-4f);
        }

        [Test]
        public void Time_never_goes_below_zero()
        {
            var clock = new CombatClock();
            clock.Now(100.0);
            Assert.AreEqual(0f, clock.Now(99.0));
        }

        [Test]
        public void A_huge_server_time_keeps_millisecond_resolution_inside_the_session()
        {
            var clock = new CombatClock();
            var origin = 86400.0 * 30.0;
            clock.Now(origin);
            var a = clock.Now(origin + 3600.0);
            var b = clock.Now(origin + 3600.0 + 1.0 / 30.0);
            Assert.AreEqual(1f / 30f, b - a, 0.002f);
        }

        [Test]
        public void Reset_starts_a_new_session_at_zero()
        {
            var clock = new CombatClock();
            clock.Now(10.0);
            clock.Now(20.0);
            clock.Reset();
            Assert.AreEqual(0f, clock.Now(500.0));
        }

        [Test]
        public void Every_acquirer_shares_one_clock_until_the_last_one_releases_it()
        {
            var a = CombatClock.Acquire();
            a.Now(100.0);
            var b = CombatClock.Acquire();
            Assert.AreSame(a, b);
            Assert.AreEqual(2, CombatClock.Users);

            CombatClock.Release();
            Assert.AreSame(a, CombatClock.Acquire(), "still shared while one user remains");
            CombatClock.Release();
            CombatClock.Release();
            Assert.AreEqual(0, CombatClock.Users);

            var fresh = CombatClock.Acquire();
            Assert.AreNotSame(a, fresh, "a new session gets a new clock");
            Assert.AreEqual(0f, fresh.Now(9999.0));
        }
    }
}

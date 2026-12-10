using HexFall.Net;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // When a player's respawn circle must appear and close, from the replicated rising flag alone.
    public class RespawnCircleCuesTests
    {
        private RespawnCircleCues _cues;

        [SetUp]
        public void SetUp() => _cues = new RespawnCircleCues();

        [Test]
        public void Nothing_happens_before_a_rise()
        {
            Assert.AreEqual(RespawnCircleCue.None, _cues.Frame());
            Assert.IsFalse(_cues.Present);
        }

        [Test]
        public void A_rise_spawns_the_circle_on_the_next_frame_not_at_once()
        {
            Assert.AreEqual(RespawnCircleCue.None, _cues.SetRising(true));
            Assert.AreEqual(RespawnCircleCue.Spawn, _cues.Frame());
            Assert.IsTrue(_cues.Present);
        }

        [Test]
        public void The_circle_spawns_once_per_rise()
        {
            _cues.SetRising(true);
            _cues.Frame();

            Assert.AreEqual(RespawnCircleCue.None, _cues.Frame());
            Assert.AreEqual(RespawnCircleCue.None, _cues.SetRising(true));
            Assert.AreEqual(RespawnCircleCue.None, _cues.Frame());
        }

        [Test]
        public void The_end_of_the_rise_closes_the_circle_once()
        {
            _cues.SetRising(true);
            _cues.Frame();

            Assert.AreEqual(RespawnCircleCue.Close, _cues.SetRising(false));
            Assert.IsFalse(_cues.Present);
            Assert.AreEqual(RespawnCircleCue.None, _cues.SetRising(false));
        }

        [Test]
        public void A_rise_that_ends_before_the_next_frame_never_spawns_a_circle()
        {
            _cues.SetRising(true);

            Assert.AreEqual(RespawnCircleCue.None, _cues.SetRising(false));
            Assert.AreEqual(RespawnCircleCue.None, _cues.Frame());
        }

        [Test]
        public void A_later_rise_spawns_a_fresh_circle()
        {
            _cues.SetRising(true);
            _cues.Frame();
            _cues.SetRising(false);

            _cues.SetRising(true);

            Assert.AreEqual(RespawnCircleCue.Spawn, _cues.Frame());
        }

        [Test]
        public void Releasing_closes_a_present_circle()
        {
            _cues.SetRising(true);
            _cues.Frame();

            Assert.AreEqual(RespawnCircleCue.Close, _cues.Release());
            Assert.IsFalse(_cues.Present);
            Assert.AreEqual(RespawnCircleCue.None, _cues.Release());
        }

        [Test]
        public void Releasing_drops_a_spawn_that_was_still_waiting()
        {
            _cues.SetRising(true);

            Assert.AreEqual(RespawnCircleCue.None, _cues.Release());
            Assert.AreEqual(RespawnCircleCue.None, _cues.Frame());
        }
    }
}

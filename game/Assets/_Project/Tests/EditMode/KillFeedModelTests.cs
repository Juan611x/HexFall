using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    public class KillFeedModelTests
    {
        private Texture2D _fire;
        private Texture2D _skull;

        [SetUp]
        public void SetUp()
        {
            _fire = new Texture2D(16, 16);
            _skull = new Texture2D(16, 16);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_fire);
            Object.DestroyImmediate(_skull);
        }

        private KillFeedEntry Kill(string killer, string victim, bool killerIsLocal = false, bool victimIsLocal = false) =>
            new KillFeedEntry(killer, killerIsLocal, _fire, victim, victimIsLocal);

        [Test]
        public void The_newest_line_is_on_top()
        {
            var model = new KillFeedModel(new KillFeedSettings());
            model.Add(Kill("Ana", "Bo"), 0f);
            model.Add(Kill("Cy", "Di"), 1f);

            var lines = model.Lines(1f);

            Assert.AreEqual(2, lines.Count);
            Assert.AreEqual("Cy", lines[0].Entry.Killer);
            Assert.AreEqual("Ana", lines[1].Entry.Killer);
        }

        [Test]
        public void The_feed_keeps_five_lines_and_drops_the_oldest()
        {
            var model = new KillFeedModel(new KillFeedSettings());
            for (var i = 0; i < 7; i++) model.Add(Kill("K" + i, "V" + i), i * 0.1f);

            var lines = model.Lines(0.7f);

            Assert.AreEqual(5, lines.Count);
            Assert.AreEqual("K6", lines[0].Entry.Killer);
            Assert.AreEqual("K2", lines[4].Entry.Killer);
        }

        [Test]
        public void A_line_expires_after_the_tunable_time()
        {
            var model = new KillFeedModel(new KillFeedSettings { LifetimeSeconds = 4f });
            model.Add(Kill("Ana", "Bo"), 10f);

            Assert.AreEqual(1, model.Lines(13.9f).Count, "still there");
            Assert.IsTrue(model.Prune(14f), "gone at the lifetime");
            Assert.AreEqual(0, model.Lines(14f).Count);
            Assert.IsFalse(model.Prune(15f), "nothing left to drop");
        }

        [Test]
        public void The_default_lifetime_is_six_seconds()
        {
            Assert.AreEqual(6f, new KillFeedSettings().LifetimeSeconds);
            Assert.AreEqual(5, new KillFeedSettings().MaxLines);
        }

        [Test]
        public void Older_lines_are_dimmer_in_steps()
        {
            var model = new KillFeedModel(new KillFeedSettings());
            for (var i = 0; i < 5; i++) model.Add(Kill("K" + i, "V"), 0f);

            var opacity = model.Lines(0f).Select(line => line.Opacity).ToArray();

            Assert.AreEqual(1f, opacity[0]);
            for (var i = 1; i < opacity.Length; i++) Assert.Less(opacity[i], opacity[i - 1], "line " + i);
            Assert.Greater(opacity[4], 0f);
        }

        [Test]
        public void A_line_fades_out_over_the_last_second_of_its_life()
        {
            var model = new KillFeedModel(new KillFeedSettings { LifetimeSeconds = 6f, FadeSeconds = 1f });
            model.Add(Kill("Ana", "Bo"), 0f);

            Assert.AreEqual(1f, model.Lines(4.9f)[0].Opacity, 1e-4f, "full before the fade");
            Assert.AreEqual(0.5f, model.Lines(5.5f)[0].Opacity, 1e-4f, "half way through the fade");
            Assert.Less(model.Lines(5.99f)[0].Opacity, 0.05f, "almost gone");
        }

        [Test]
        public void A_line_with_the_local_player_knows_which_side_is_you()
        {
            var asKiller = Kill("Me", "Bo", killerIsLocal: true);
            var asVictim = Kill("Ana", "Me", victimIsLocal: true);
            var stranger = Kill("Ana", "Bo");

            Assert.IsTrue(asKiller.InvolvesLocal);
            Assert.IsTrue(asKiller.KillerIsLocal);
            Assert.IsFalse(asKiller.VictimIsLocal);
            Assert.IsTrue(asVictim.InvolvesLocal);
            Assert.IsTrue(asVictim.VictimIsLocal);
            Assert.IsFalse(stranger.InvolvesLocal);
        }

        [Test]
        public void A_self_or_environment_elimination_is_a_skull_and_the_victim_only()
        {
            var fall = KillFeedEntry.Fall("Bo", true, _skull);

            Assert.IsFalse(fall.HasKiller);
            Assert.AreEqual("Bo", fall.Victim);
            Assert.AreSame(_skull, fall.Glyph);
            Assert.IsTrue(fall.InvolvesLocal);
            Assert.IsFalse(fall.KillerIsLocal);
        }

        [Test]
        public void A_kill_without_a_glyph_falls_back_to_the_given_glyph()
        {
            var entry = KillFeedEntry.Kill("Ana", false, null, "Bo", false, _skull);

            Assert.AreSame(_skull, entry.Glyph);
            Assert.IsTrue(entry.HasKiller);
        }

        [Test]
        public void The_version_changes_when_lines_come_or_go()
        {
            var model = new KillFeedModel(new KillFeedSettings { LifetimeSeconds = 2f });
            var start = model.Version;
            model.Add(Kill("Ana", "Bo"), 0f);
            var added = model.Version;
            model.Prune(2f);

            Assert.AreNotEqual(start, added);
            Assert.AreNotEqual(added, model.Version);
        }
    }
}

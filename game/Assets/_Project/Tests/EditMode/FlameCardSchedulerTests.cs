using System;
using System.Linq;
using HexFall.Player;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // The flame cards orbiting the fire orb: a pure scheduler that keeps N cards alive, each with an angle that
    // advances around the vertical axis, a fade in/out over its life, jittered height and radius, and staggered
    // expiries so the cards never vanish together.
    public class FlameCardSchedulerTests
    {
        private static FlameCardScheduler Make(int seed, int count = 5, float speed = 90f, bool randomDirection = false,
            float minLife = 1f, float maxLife = 1.8f, float minGap = 0.15f) =>
            new FlameCardScheduler(new Random(seed), count, speed, randomDirection, minLife, maxLife,
                minHeight: -0.3f, maxHeight: 0.5f, minRadius: 1.1f, maxRadius: 1.3f, minExpiryGap: minGap);

        private static float Wrap(float degrees)
        {
            degrees %= 360f;
            return degrees < 0f ? degrees + 360f : degrees;
        }

        // ---- construction ----------------------------------------------------------------------------------------

        [Test]
        public void Defaults_keep_five_cards_inside_the_configured_bounds()
        {
            var scheduler = new FlameCardScheduler(new Random(1));

            Assert.AreEqual(5, scheduler.Cards.Count);
            foreach (var card in scheduler.Cards)
            {
                Assert.That(card.Progress, Is.InRange(0f, 1f));
                Assert.That(card.Fade, Is.InRange(0f, 1f));
                Assert.That(card.AngleDegrees, Is.InRange(0f, 360f));
                Assert.Greater(card.Lifetime, 0f);
                Assert.Greater(card.Radius, 1f, "cards float just outside the sphere");
            }
        }

        [Test]
        public void Constructor_rejects_bad_arguments()
        {
            var r = new Random(1);
            Assert.Throws<ArgumentNullException>(() => new FlameCardScheduler(null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FlameCardScheduler(r, count: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FlameCardScheduler(r, count: 13));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FlameCardScheduler(r, angularSpeedDegrees: -1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FlameCardScheduler(r, angularSpeedDegrees: float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FlameCardScheduler(r, angularSpeedDegrees: float.PositiveInfinity));
            Assert.Throws<ArgumentException>(() => new FlameCardScheduler(r, minLifetime: 0f));
            Assert.Throws<ArgumentException>(() => new FlameCardScheduler(r, minLifetime: 2f, maxLifetime: 1f));
            Assert.Throws<ArgumentException>(() => new FlameCardScheduler(r, minLifetime: float.NaN));
            Assert.Throws<ArgumentException>(() => new FlameCardScheduler(r, minHeight: 1f, maxHeight: 0f));
            Assert.Throws<ArgumentException>(() => new FlameCardScheduler(r, minHeight: float.NaN));
            Assert.Throws<ArgumentException>(() => new FlameCardScheduler(r, minRadius: 0f));
            Assert.Throws<ArgumentException>(() => new FlameCardScheduler(r, minRadius: 1.5f, maxRadius: 1.2f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FlameCardScheduler(r, minExpiryGap: -0.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FlameCardScheduler(r, minExpiryGap: float.NaN));
        }

        // ---- motion ----------------------------------------------------------------------------------------------

        [Test]
        public void Cards_advance_horizontally_at_the_angular_speed()
        {
            var scheduler = Make(3, minLife: 50f, maxLife: 50f, speed: 90f); // nothing respawns in this test
            var before = scheduler.Cards.Select(c => c.AngleDegrees).ToArray();

            scheduler.Tick(0.5f);

            for (int i = 0; i < before.Length; i++)
                Assert.AreEqual(Wrap(before[i] + 45f), scheduler.Cards[i].AngleDegrees, 1e-3f, "card " + i);
        }

        [Test]
        public void Cards_keep_their_height_and_radius_during_their_life()
        {
            var scheduler = Make(4, minLife: 50f, maxLife: 50f);
            var heights = scheduler.Cards.Select(c => c.Height).ToArray();
            var radii = scheduler.Cards.Select(c => c.Radius).ToArray();

            scheduler.Tick(1f);

            CollectionAssert.AreEqual(heights, scheduler.Cards.Select(c => c.Height).ToArray());
            CollectionAssert.AreEqual(radii, scheduler.Cards.Select(c => c.Radius).ToArray());
        }

        [Test]
        public void Without_random_direction_every_card_turns_the_same_way()
        {
            foreach (int seed in new[] { 1, 2, 3 })
                Assert.IsTrue(Make(seed).Cards.All(c => c.Direction == 1f));
        }

        [Test]
        public void With_random_direction_cards_turn_both_ways_and_the_angle_follows_the_sign()
        {
            var signs = Enumerable.Range(1, 6).SelectMany(seed => Make(seed, count: 8, randomDirection: true).Cards.Select(c => c.Direction)).ToArray();
            CollectionAssert.Contains(signs, 1f);
            CollectionAssert.Contains(signs, -1f);

            var scheduler = Make(2, count: 8, randomDirection: true, minLife: 50f, maxLife: 50f, speed: 90f);
            var before = scheduler.Cards.ToArray();
            scheduler.Tick(0.25f);
            for (int i = 0; i < before.Length; i++)
                Assert.AreEqual(Wrap(before[i].AngleDegrees + before[i].Direction * 22.5f), scheduler.Cards[i].AngleDegrees, 1e-3f);
        }

        // ---- life ------------------------------------------------------------------------------------------------

        [Test]
        public void Fade_is_zero_at_both_ends_of_the_life_and_full_in_the_middle()
        {
            Assert.AreEqual(0f, FlameCardScheduler.FadeAt(0f), 1e-5f);
            Assert.AreEqual(1f, FlameCardScheduler.FadeAt(0.45f), 1e-5f);
            Assert.AreEqual(0f, FlameCardScheduler.FadeAt(1f), 1e-5f);
            Assert.AreEqual(0f, FlameCardScheduler.FadeAt(float.NaN), "an unknown progress is invisible");
        }

        [Test]
        public void Fade_rises_then_falls_without_overshoot()
        {
            float last = 0f;
            for (float p = 0f; p <= 0.2f; p += 0.01f)
            {
                float f = FlameCardScheduler.FadeAt(p);
                Assert.GreaterOrEqual(f, last - 1e-6f);
                last = f;
            }
            Assert.AreEqual(1f, FlameCardScheduler.FadeAt(0.3f), 1e-5f, "full opacity through the hold");
            last = 1f;
            for (float p = 0.65f; p <= 1f; p += 0.01f)
            {
                float f = FlameCardScheduler.FadeAt(p);
                Assert.LessOrEqual(f, last + 1e-6f);
                Assert.That(f, Is.InRange(0f, 1f));
                last = f;
            }
        }

        [Test]
        public void An_expired_card_respawns_with_a_new_height_inside_the_bounds()
        {
            var scheduler = Make(5, minLife: 1f, maxLife: 1.2f);
            var seen = new System.Collections.Generic.HashSet<float>();
            for (int i = 0; i < 600; i++)
            {
                scheduler.Tick(1f / 60f);
                foreach (var c in scheduler.Cards)
                {
                    seen.Add(c.Height);
                    Assert.That(c.Height, Is.InRange(-0.3f, 0.5f));
                    Assert.That(c.Radius, Is.InRange(1.1f, 1.3f));
                    Assert.That(c.Progress, Is.InRange(0f, 1f));
                    Assert.That(c.Lifetime, Is.InRange(1f, 1.2f));
                }
            }
            Assert.Greater(seen.Count, 5, "new cards came with new heights");
        }

        // ---- stagger ---------------------------------------------------------------------------------------------

        [Test]
        public void Initial_expiries_are_spread_across_the_life()
        {
            var scheduler = Make(1, minLife: 2f, maxLife: 2f);

            var remaining = scheduler.Cards.Select(c => c.Lifetime * (1f - c.Progress)).OrderBy(x => x).ToArray();

            for (int i = 1; i < remaining.Length; i++)
                Assert.GreaterOrEqual(remaining[i] - remaining[i - 1], 0.5f / 5f * 2f - 1e-4f, "gap " + i);
        }

        [Test]
        public void Expiries_stay_apart_over_time()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                var scheduler = Make(seed);
                float worst = float.MaxValue;
                for (int i = 0; i < 1500; i++)
                {
                    scheduler.Tick(1f / 60f);
                    var remaining = scheduler.Cards.Select(c => c.Lifetime * (1f - c.Progress)).OrderBy(x => x).ToArray();
                    for (int k = 1; k < remaining.Length; k++) worst = Math.Min(worst, remaining[k] - remaining[k - 1]);
                }
                Assert.GreaterOrEqual(worst, 0.04f, "seed " + seed);
            }
        }

        [Test]
        public void A_hitch_does_not_make_the_cards_respawn_together()
        {
            var scheduler = Make(7);

            scheduler.Tick(30f);

            var remaining = scheduler.Cards.Select(c => c.Lifetime * (1f - c.Progress)).OrderBy(x => x).ToArray();
            for (int k = 1; k < remaining.Length; k++) Assert.Greater(remaining[k] - remaining[k - 1], 0.02f);
            foreach (var c in scheduler.Cards) Assert.That(c.Progress, Is.InRange(0f, 1f));
        }

        // ---- robustness / determinism ----------------------------------------------------------------------------

        [Test]
        public void Negative_nan_and_infinite_deltas_are_ignored()
        {
            var scheduler = Make(9);
            var before = scheduler.Cards.ToArray();

            scheduler.Tick(-1f);
            scheduler.Tick(float.NaN);
            scheduler.Tick(float.PositiveInfinity);
            scheduler.Tick(0f);

            CollectionAssert.AreEqual(before, scheduler.Cards.ToArray());
        }

        [Test]
        public void The_same_seed_gives_the_same_cards_and_another_seed_does_not()
        {
            var a = Make(11);
            var b = Make(11);
            var c = Make(12);
            for (int i = 0; i < 300; i++)
            {
                a.Tick(0.016f);
                b.Tick(0.016f);
                c.Tick(0.016f);
            }

            CollectionAssert.AreEqual(a.Cards.ToArray(), b.Cards.ToArray());
            CollectionAssert.AreNotEqual(a.Cards.ToArray(), c.Cards.ToArray());
        }

        // ---- spawn generation ------------------------------------------------------------------------------------

        [Test]
        public void Cards_start_at_generation_zero_and_each_respawn_counts_once()
        {
            var scheduler = Make(21);
            Assert.IsTrue(scheduler.Cards.All(c => c.Generation == 0));

            var last = scheduler.Cards.Select(c => c.Generation).ToArray();
            bool respawned = false;
            for (int step = 0; step < 600; step++)
            {
                scheduler.Tick(0.016f);
                for (int i = 0; i < last.Length; i++)
                {
                    int g = scheduler.Cards[i].Generation;
                    Assert.That(g - last[i], Is.InRange(0, 1), "one respawn per tick at most");
                    respawned |= g != last[i];
                    last[i] = g;
                }
            }

            Assert.IsTrue(respawned, "cards respawn over ten seconds");
        }

        [Test]
        public void A_big_hitch_still_gives_every_expired_card_a_new_generation()
        {
            var scheduler = Make(22);

            scheduler.Tick(50f);

            Assert.IsTrue(scheduler.Cards.All(c => c.Generation == 1), "each card respawned once, however many lifetimes the hitch skipped");
        }
    }
}

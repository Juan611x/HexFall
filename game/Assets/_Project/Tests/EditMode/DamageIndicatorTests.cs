using System.Collections.Generic;
using HexFall.Player;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The pure side of the directional damage indicator: where a hit came from on screen, how long and how strongly
    // each mark shows, and where the runes sit along the arc.
    public class DamageIndicatorTests
    {
        private static readonly Vector3 Viewer = new Vector3(2f, 1.7f, 3f);

        // --- Screen angle ---

        [Test]
        public void A_hit_from_straight_ahead_is_at_zero()
        {
            Assert.AreEqual(0f, DamageDirection.ScreenAngle(Viewer + new Vector3(0f, 0f, 10f), Viewer, Vector3.forward), 0.01f);
        }

        [Test]
        public void A_hit_from_the_right_is_at_ninety()
        {
            Assert.AreEqual(90f, DamageDirection.ScreenAngle(Viewer + new Vector3(10f, 0f, 0f), Viewer, Vector3.forward), 0.01f);
        }

        [Test]
        public void A_hit_from_behind_is_at_one_eighty()
        {
            Assert.AreEqual(180f, DamageDirection.ScreenAngle(Viewer + new Vector3(0f, 0f, -10f), Viewer, Vector3.forward), 0.01f);
        }

        [Test]
        public void A_hit_from_the_left_is_at_two_seventy()
        {
            Assert.AreEqual(270f, DamageDirection.ScreenAngle(Viewer + new Vector3(-10f, 0f, 0f), Viewer, Vector3.forward), 0.01f);
        }

        [Test]
        public void The_angle_turns_with_the_viewer()
        {
            // Looking along +X (Unity is left-handed), -Z is on the right and +Z on the left.
            Assert.AreEqual(90f, DamageDirection.ScreenAngle(Viewer + new Vector3(0f, 0f, -10f), Viewer, Vector3.right), 0.01f);
            Assert.AreEqual(270f, DamageDirection.ScreenAngle(Viewer + new Vector3(0f, 0f, 10f), Viewer, Vector3.right), 0.01f);
        }

        [Test]
        public void Height_and_camera_pitch_do_not_matter()
        {
            var pitched = new Vector3(0f, -0.7f, 1f);
            Assert.AreEqual(0f, DamageDirection.ScreenAngle(Viewer + new Vector3(0f, 8f, 10f), Viewer, pitched), 0.01f);
        }

        [Test]
        public void A_hit_from_the_viewers_own_spot_has_no_direction_so_it_is_at_zero()
        {
            Assert.AreEqual(0f, DamageDirection.ScreenAngle(Viewer + new Vector3(0f, 5f, 0f), Viewer, Vector3.forward));
        }

        [Test]
        public void A_viewer_looking_straight_down_still_gets_an_angle()
        {
            var angle = DamageDirection.ScreenAngle(Viewer + new Vector3(10f, 0f, 0f), Viewer, Vector3.down);
            Assert.AreEqual(90f, angle, 0.01f, "falls back to facing +Z");
        }

        // --- Strength ---

        [Test]
        public void Nothing_taken_gives_no_strength()
        {
            Assert.AreEqual(0f, DamageIndicatorTracker.StrengthOf(0, 100));
            Assert.AreEqual(0f, DamageIndicatorTracker.StrengthOf(30, 0), "no max health to compare with");
        }

        [Test]
        public void Strength_grows_from_the_minimum_to_one()
        {
            Assert.AreEqual(0.35f, DamageIndicatorTracker.StrengthOf(1, 1000, 0.35f), 0.01f);
            Assert.AreEqual(0.675f, DamageIndicatorTracker.StrengthOf(50, 100, 0.35f), 0.001f);
            Assert.AreEqual(1f, DamageIndicatorTracker.StrengthOf(100, 100, 0.35f), 0.001f);
            Assert.AreEqual(1f, DamageIndicatorTracker.StrengthOf(500, 100, 0.35f), "clamped");
        }

        // --- Tracker ---

        [Test]
        public void A_hit_adds_a_mark_at_full_alpha()
        {
            var tracker = new DamageIndicatorTracker(1.5f, 4, 2f);

            tracker.Add(new Vector3(0f, 0f, 10f), 0.8f);

            Assert.AreEqual(1, tracker.Count);
            Assert.AreEqual(0.8f, tracker.Marks[0].Alpha, 0.001f);
            Assert.AreEqual(new Vector3(0f, 0f, 10f), tracker.Marks[0].Origin);
        }

        [Test]
        public void A_hit_with_no_strength_adds_nothing()
        {
            var tracker = new DamageIndicatorTracker(1.5f, 4, 2f);

            tracker.Add(Vector3.forward, 0f);

            Assert.AreEqual(0, tracker.Count);
        }

        [Test]
        public void A_mark_fades_out_over_its_lifetime_and_is_removed()
        {
            var tracker = new DamageIndicatorTracker(2f, 4, 2f);
            tracker.Add(Vector3.forward * 10f, 1f);

            tracker.Step(1f);
            Assert.AreEqual(0.25f, tracker.Marks[0].Alpha, 0.001f, "half way: (1 - t)^2");

            tracker.Step(0.99f);
            Assert.Greater(tracker.Marks[0].Alpha, 0f);
            Assert.Less(tracker.Marks[0].Alpha, 0.01f);

            tracker.Step(0.02f);
            Assert.AreEqual(0, tracker.Count);
        }

        [Test]
        public void Alpha_never_rises_while_a_mark_ages()
        {
            var tracker = new DamageIndicatorTracker(1.5f, 4, 2f);
            tracker.Add(Vector3.forward * 10f, 1f);
            var last = tracker.Marks[0].Alpha;

            for (var i = 0; i < 14; i++)
            {
                tracker.Step(0.1f);
                var alpha = tracker.Marks[0].Alpha;
                Assert.LessOrEqual(alpha, last);
                last = alpha;
            }
        }

        [Test]
        public void A_bad_time_step_changes_nothing()
        {
            var tracker = new DamageIndicatorTracker(1.5f, 4, 2f);
            tracker.Add(Vector3.forward * 10f, 1f);

            tracker.Step(-1f);
            tracker.Step(float.NaN);

            Assert.AreEqual(1f, tracker.Marks[0].Alpha, 0.001f);
        }

        [Test]
        public void A_second_hit_from_about_the_same_place_refreshes_the_mark()
        {
            var tracker = new DamageIndicatorTracker(2f, 4, 2f);
            tracker.Add(new Vector3(0f, 0f, 10f), 0.5f);
            tracker.Step(1f);

            tracker.Add(new Vector3(1f, 0f, 10.5f), 0.5f);

            Assert.AreEqual(1, tracker.Count, "no stacking");
            Assert.AreEqual(0.5f, tracker.Marks[0].Alpha, 0.001f, "age restarted");
            Assert.AreEqual(new Vector3(1f, 0f, 10.5f), tracker.Marks[0].Origin, "follows the attacker");
        }

        [Test]
        public void A_refresh_keeps_the_stronger_of_the_two()
        {
            var tracker = new DamageIndicatorTracker(2f, 4, 2f);
            tracker.Add(Vector3.forward * 10f, 0.9f);

            tracker.Add(Vector3.forward * 10f, 0.4f);

            Assert.AreEqual(0.9f, tracker.Marks[0].Alpha, 0.001f);
        }

        [Test]
        public void Hits_from_different_places_make_separate_marks()
        {
            var tracker = new DamageIndicatorTracker(2f, 4, 2f);

            tracker.Add(new Vector3(0f, 0f, 10f), 0.5f);
            tracker.Add(new Vector3(0f, 0f, -10f), 0.5f);

            Assert.AreEqual(2, tracker.Count);
        }

        [Test]
        public void An_expired_mark_is_not_refreshed_but_replaced()
        {
            var tracker = new DamageIndicatorTracker(1f, 4, 2f);
            tracker.Add(Vector3.forward * 10f, 0.5f);
            tracker.Step(2f);

            tracker.Add(Vector3.forward * 10f, 0.7f);

            Assert.AreEqual(1, tracker.Count);
            Assert.AreEqual(0.7f, tracker.Marks[0].Alpha, 0.001f);
        }

        [Test]
        public void Past_the_cap_the_oldest_mark_goes()
        {
            var tracker = new DamageIndicatorTracker(5f, 2, 1f);
            tracker.Add(new Vector3(0f, 0f, 10f), 1f);
            tracker.Step(1f);
            tracker.Add(new Vector3(0f, 0f, -10f), 1f);
            tracker.Step(1f);

            tracker.Add(new Vector3(10f, 0f, 0f), 1f);

            Assert.AreEqual(2, tracker.Count);
            foreach (var mark in tracker.Marks) Assert.AreNotEqual(new Vector3(0f, 0f, 10f), mark.Origin, "the oldest was dropped");
        }

        [Test]
        public void Clear_removes_every_mark()
        {
            var tracker = new DamageIndicatorTracker(2f, 4, 2f);
            tracker.Add(Vector3.forward * 10f, 1f);

            tracker.Clear();

            Assert.AreEqual(0, tracker.Count);
        }

        // --- Rune layout ---

        [Test]
        public void Runes_sit_symmetrically_around_the_tip()
        {
            var runes = RuneArcLayout.Build(48f, 0.14f, 18);

            Assert.AreEqual(runes.Count % 2, 0);
            var offsets = new List<float>();
            foreach (var rune in runes) offsets.Add(rune.AngleOffset);
            foreach (var offset in offsets) Assert.Contains(-offset, offsets);
        }

        [Test]
        public void Runes_stay_inside_the_span_and_leave_a_gap_at_the_tip()
        {
            var runes = RuneArcLayout.Build(48f, 0.14f, 18);

            foreach (var rune in runes)
            {
                Assert.LessOrEqual(Mathf.Abs(rune.AngleOffset), 48f);
                Assert.GreaterOrEqual(Mathf.Abs(rune.AngleOffset), 48f * 0.14f);
            }
        }

        [Test]
        public void Runes_grow_toward_the_tip_and_sizes_are_a_factor_of_one_at_most()
        {
            var runes = RuneArcLayout.Build(48f, 0.14f, 18);

            foreach (var a in runes)
            {
                Assert.That(a.Size, Is.InRange(0f, 1f));
                foreach (var b in runes)
                    if (Mathf.Abs(a.AngleOffset) < Mathf.Abs(b.AngleOffset)) Assert.GreaterOrEqual(a.Size, b.Size);
            }
        }

        [Test]
        public void The_size_follows_one_minus_the_distance_to_the_tip_to_the_power_one_point_six()
        {
            var runes = RuneArcLayout.Build(48f, 0.14f, 18);
            var rune = runes[0];

            var off = Mathf.Abs(rune.AngleOffset) / 48f;
            Assert.AreEqual(Mathf.Pow(1f - off, 1.6f), rune.Size, 0.001f);
        }

        [Test]
        public void Without_runes_or_a_span_the_layout_is_empty()
        {
            Assert.AreEqual(0, RuneArcLayout.Build(48f, 0.14f, 0).Count);
            Assert.AreEqual(0, RuneArcLayout.Build(0f, 0.14f, 18).Count);
        }
    }
}

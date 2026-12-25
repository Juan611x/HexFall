using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    public class SceneTransitionTimelineTests
    {
        private const float Step = 0.05f;

        private static void Run(SceneTransitionTimeline timeline, float seconds, float loaded, bool ready)
        {
            for (var t = 0f; t < seconds - 0.001f; t += Step) timeline.Tick(Step, loaded, ready);
        }

        private static SceneTransitionTimeline Loading()
        {
            var timeline = new SceneTransitionTimeline();
            timeline.Begin(true);
            Assert.AreEqual(TransitionPhase.Loading, timeline.Phase);
            return timeline;
        }

        [Test]
        public void It_does_nothing_until_it_begins()
        {
            var timeline = new SceneTransitionTimeline();
            timeline.Tick(1f, 1f, true);
            Assert.AreEqual(TransitionPhase.Idle, timeline.Phase);
            Assert.AreEqual(0f, timeline.Opacity);
        }

        [Test]
        public void It_loads_only_once_the_screen_is_fully_covered()
        {
            var timeline = new SceneTransitionTimeline();
            timeline.Begin(false);

            timeline.Tick(SceneTransitionTimeline.CoverSeconds / 2f, 0f, false);
            timeline.Tick(0.01f, 0f, false);
            Assert.AreEqual(TransitionPhase.Covering, timeline.Phase);
            Assert.That(timeline.Opacity, Is.GreaterThan(0f).And.LessThan(1f));

            Run(timeline, SceneTransitionTimeline.CoverSeconds, 0f, false);
            Assert.AreEqual(TransitionPhase.Loading, timeline.Phase);
            Assert.AreEqual(1f, timeline.Opacity);
        }

        [Test]
        public void A_cut_covers_at_once() => Assert.AreEqual(1f, Loading().Opacity);

        [Test]
        public void A_fast_load_still_shows_the_screen_for_the_minimum()
        {
            var timeline = Loading();
            Run(timeline, SceneTransitionTimeline.MinimumSeconds - Step, 1f, true);
            Assert.AreEqual(TransitionPhase.Loading, timeline.Phase);
            Run(timeline, 2f * Step, 1f, true);
            Assert.AreEqual(TransitionPhase.Revealing, timeline.Phase);
        }

        [Test]
        public void It_stays_covered_while_the_scene_is_not_ready()
        {
            var timeline = Loading();
            Run(timeline, 20f, 1f, false);
            Assert.AreEqual(TransitionPhase.Loading, timeline.Phase);
            Assert.AreEqual(1f, timeline.Opacity);
            Assert.Less(timeline.Progress, 1f, "a full circle means ready");
        }

        [Test]
        public void The_circle_is_full_while_only_others_are_missing()
        {
            var timeline = Loading();
            for (var i = 0; i < 100; i++) timeline.Tick(Step, 1f, false, true);
            Assert.AreEqual(TransitionPhase.Loading, timeline.Phase);
            Assert.AreEqual(1f, timeline.Progress);
        }

        [Test]
        public void Progress_follows_the_load_smoothly_and_never_goes_back()
        {
            var timeline = Loading();
            timeline.Tick(Step, 0.5f, false);
            Assert.That(timeline.Progress, Is.EqualTo(Step * SceneTransitionTimeline.FillPerSecond).Within(0.001f));
            Run(timeline, 1f, 0.5f, false);
            var reached = timeline.Progress;
            Assert.That(reached, Is.EqualTo(0.5f).Within(0.001f));
            Run(timeline, 1f, 0.1f, false);
            Assert.AreEqual(reached, timeline.Progress);
        }

        [Test]
        public void It_reveals_with_a_full_circle_and_ends_idle()
        {
            var timeline = Loading();
            Run(timeline, 1f, 1f, true);
            Assert.AreEqual(1f, timeline.Progress);
            Run(timeline, SceneTransitionTimeline.RevealSeconds + Step, 1f, true);
            Assert.AreEqual(TransitionPhase.Idle, timeline.Phase);
            Assert.AreEqual(0f, timeline.Opacity);
        }

        [Test]
        public void A_frozen_frame_does_not_skip_the_fade()
        {
            var timeline = new SceneTransitionTimeline();
            timeline.Begin(false);
            timeline.Tick(5f, 0f, false);
            Assert.AreEqual(TransitionPhase.Covering, timeline.Phase);
        }

        [Test]
        public void Beginning_again_while_revealing_covers_from_where_it_is()
        {
            var timeline = Loading();
            while (timeline.Phase == TransitionPhase.Loading && timeline.Progress < 2f) timeline.Tick(Step, 1f, true);
            timeline.Tick(Step, 1f, true);
            var opacity = timeline.Opacity;
            Assert.That(opacity, Is.GreaterThan(0f).And.LessThan(1f));

            timeline.Begin(false);

            Assert.AreEqual(TransitionPhase.Covering, timeline.Phase);
            Assert.AreEqual(opacity, timeline.Opacity);
            Assert.AreEqual(0f, timeline.Progress);
        }
    }

    public class RuneProgressOutlineTests
    {
        private static List<Vector2> Outline(float fraction)
        {
            var points = new List<Vector2>();
            RuneProgressElement.Outline(fraction, points);
            return points;
        }

        private static void AssertNear(float x, float y, Vector2 point)
        {
            Assert.That(point.x, Is.EqualTo(x).Within(0.001f));
            Assert.That(point.y, Is.EqualTo(y).Within(0.001f));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        public void Nothing_is_lit_at_zero(float fraction) => Assert.IsEmpty(Outline(fraction));

        // Unit square, y down, clockwise from the top centre.
        [TestCase(0.25f, 1f, 0.5f, 3)]
        [TestCase(0.5f, 0.5f, 1f, 4)]
        [TestCase(0.75f, 0f, 0.5f, 5)]
        [TestCase(1f, 0.5f, 0f, 6)]
        [TestCase(3f, 0.5f, 0f, 6)]
        public void It_grows_clockwise_from_the_top(float fraction, float endX, float endY, int count)
        {
            var points = Outline(fraction);
            Assert.AreEqual(count, points.Count);
            AssertNear(0.5f, 0f, points[0]);
            AssertNear(1f, 0f, points[1]);
            AssertNear(endX, endY, points[points.Count - 1]);
        }

        [Test]
        public void An_end_on_a_corner_does_not_repeat_it()
        {
            var points = Outline(0.125f);
            Assert.AreEqual(2, points.Count);
            AssertNear(1f, 0f, points[1]);
        }
    }
}

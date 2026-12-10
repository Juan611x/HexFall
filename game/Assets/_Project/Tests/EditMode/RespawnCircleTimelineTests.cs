using HexFall.World.RuneCircles;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // The respawn circle timeline: grow, hold open, shrink, done; pure and driven by Tick.
    public class RespawnCircleTimelineTests
    {
        private const float Grow = 0.5f;
        private const float Shrink = 0.4f;

        private static RespawnCircleTimeline New() => new RespawnCircleTimeline(Grow, Shrink);

        [Test]
        public void StartsIdleAtZeroScaleAndStaysThereUntilOpened()
        {
            var timeline = New();
            timeline.Tick(1f);
            Assert.AreEqual(RespawnCirclePhase.Idle, timeline.Phase);
            Assert.AreEqual(0f, timeline.Scale);
        }

        [Test]
        public void OpenStartsGrowingFromZero()
        {
            var timeline = New();
            timeline.Open();
            Assert.AreEqual(RespawnCirclePhase.Growing, timeline.Phase);
            Assert.AreEqual(0f, timeline.Scale);
        }

        [Test]
        public void ScaleGrowsMonotonicallyAndIsEasedAtTheMiddle()
        {
            var timeline = New();
            timeline.Open();
            var previous = 0f;
            for (var i = 0; i < 4; i++)
            {
                timeline.Tick(Grow / 10f);
                Assert.Greater(timeline.Scale, previous);
                previous = timeline.Scale;
            }
            timeline.Tick(Grow / 10f); // halfway
            Assert.AreEqual(0.5f, timeline.Scale, 1e-4f, "Smoothstep is 0.5 at half time.");
            Assert.Less(previous, 0.5f);
        }

        [Test]
        public void ReachesFullScaleAndOpensAfterTheGrowDuration()
        {
            var timeline = New();
            timeline.Open();
            timeline.Tick(Grow);
            Assert.AreEqual(RespawnCirclePhase.Open, timeline.Phase);
            Assert.AreEqual(1f, timeline.Scale);
        }

        [Test]
        public void OpenedFiresExactlyOnceWhenFullScaleIsReached()
        {
            var timeline = New();
            var opened = 0;
            timeline.Opened += () => opened++;
            timeline.Open();
            timeline.Tick(Grow * 0.5f);
            Assert.AreEqual(0, opened);
            timeline.Tick(Grow);
            timeline.Tick(1f);
            timeline.Tick(1f);
            Assert.AreEqual(1, opened);
        }

        [Test]
        public void OverlargeStepStillOpensAndClampsTheScale()
        {
            var timeline = New();
            timeline.Open();
            timeline.Tick(100f);
            Assert.AreEqual(RespawnCirclePhase.Open, timeline.Phase);
            Assert.AreEqual(1f, timeline.Scale);
        }

        [Test]
        public void StaysOpenAtFullScaleUntilClosed()
        {
            var timeline = New();
            timeline.Open();
            timeline.Tick(Grow);
            timeline.Tick(30f);
            Assert.AreEqual(RespawnCirclePhase.Open, timeline.Phase);
            Assert.AreEqual(1f, timeline.Scale);
        }

        [Test]
        public void CloseShrinksFromFullToZeroThenIsDone()
        {
            var timeline = New();
            timeline.Open();
            timeline.Tick(Grow);
            timeline.Close();
            Assert.AreEqual(RespawnCirclePhase.Shrinking, timeline.Phase);
            timeline.Tick(Shrink * 0.5f);
            Assert.AreEqual(0.5f, timeline.Scale, 1e-4f);
            Assert.AreEqual(RespawnCirclePhase.Shrinking, timeline.Phase);
            timeline.Tick(Shrink);
            Assert.AreEqual(RespawnCirclePhase.Done, timeline.Phase);
            Assert.AreEqual(0f, timeline.Scale);
        }

        [Test]
        public void CloseWhileGrowingShrinksFromTheCurrentScaleWithoutOpening()
        {
            var timeline = New();
            var opened = 0;
            timeline.Opened += () => opened++;
            timeline.Open();
            timeline.Tick(Grow * 0.5f);
            var reached = timeline.Scale;
            timeline.Close();
            Assert.AreEqual(RespawnCirclePhase.Shrinking, timeline.Phase);
            Assert.AreEqual(reached, timeline.Scale, 1e-6f, "No jump on close.");
            timeline.Tick(Shrink * 0.5f);
            Assert.AreEqual(reached * 0.5f, timeline.Scale, 1e-4f);
            timeline.Tick(Shrink);
            Assert.AreEqual(RespawnCirclePhase.Done, timeline.Phase);
            Assert.AreEqual(0, opened);
        }

        [Test]
        public void CloseBeforeOpenIsDoneAtOnce()
        {
            var timeline = New();
            timeline.Close();
            Assert.AreEqual(RespawnCirclePhase.Done, timeline.Phase);
            Assert.AreEqual(0f, timeline.Scale);
        }

        [Test]
        public void OpenAfterCloseOrWhileRunningIsIgnored()
        {
            var timeline = New();
            timeline.Open();
            timeline.Tick(Grow * 0.5f);
            var scale = timeline.Scale;
            timeline.Open();
            Assert.AreEqual(RespawnCirclePhase.Growing, timeline.Phase);
            Assert.AreEqual(scale, timeline.Scale);
            timeline.Close();
            timeline.Open();
            Assert.AreEqual(RespawnCirclePhase.Shrinking, timeline.Phase);
        }

        [Test]
        public void CloseTwiceKeepsShrinkingWithoutRestarting()
        {
            var timeline = New();
            timeline.Open();
            timeline.Tick(Grow);
            timeline.Close();
            timeline.Tick(Shrink * 0.5f);
            var scale = timeline.Scale;
            timeline.Close();
            Assert.AreEqual(scale, timeline.Scale);
        }

        [Test]
        public void ZeroDurationsSnapInOneTick()
        {
            var timeline = new RespawnCircleTimeline(0f, 0f);
            timeline.Open();
            timeline.Tick(0f);
            Assert.AreEqual(RespawnCirclePhase.Open, timeline.Phase);
            Assert.AreEqual(1f, timeline.Scale);
            timeline.Close();
            timeline.Tick(0f);
            Assert.AreEqual(RespawnCirclePhase.Done, timeline.Phase);
        }

        [Test]
        public void NegativeStepsAreIgnored()
        {
            var timeline = New();
            timeline.Open();
            timeline.Tick(-1f);
            Assert.AreEqual(0f, timeline.Scale);
        }

        [Test]
        public void DoneIsTerminal()
        {
            var timeline = New();
            timeline.Close();
            timeline.Open();
            timeline.Tick(5f);
            Assert.AreEqual(RespawnCirclePhase.Done, timeline.Phase);
            Assert.AreEqual(0f, timeline.Scale);
        }

        private static RespawnCircleTimeline Held(float hold) => new RespawnCircleTimeline(Grow, Shrink, hold);

        [Test]
        public void HoldCarriesTheOvershootOfTheOpeningTick()
        {
            var timeline = new RespawnCircleTimeline(0.5f, Shrink, 2f);
            timeline.Open();
            timeline.Tick(0.6f);
            Assert.AreEqual(RespawnCirclePhase.Open, timeline.Phase);
            timeline.Tick(1.8f);
            Assert.AreEqual(RespawnCirclePhase.Open, timeline.Phase);
            timeline.Tick(0.1f);
            Assert.AreEqual(RespawnCirclePhase.Shrinking, timeline.Phase, "0.1 overshoot + 1.8 + 0.1 = 2 s fully open.");
        }

        [Test]
        public void HoldIgnoresNegativeAndZeroSteps()
        {
            var timeline = Held(1f);
            timeline.Open();
            timeline.Tick(0.5f);
            timeline.Tick(-5f);
            timeline.Tick(0f);
            timeline.Tick(0.9f);
            Assert.AreEqual(RespawnCirclePhase.Open, timeline.Phase);
            timeline.Tick(0.1f);
            Assert.AreEqual(RespawnCirclePhase.Shrinking, timeline.Phase);
        }

        [Test]
        public void ZeroHoldKeepsTheCircleOpenUntilClosed()
        {
            var timeline = Held(0f);
            timeline.Open();
            timeline.Tick(Grow);
            timeline.Tick(600f);
            Assert.AreEqual(RespawnCirclePhase.Open, timeline.Phase);
        }

        [Test]
        public void HoldDoesNotRunWhileGrowing()
        {
            var timeline = Held(1f);
            timeline.Open();
            timeline.Tick(Grow * 0.9f);
            Assert.AreEqual(RespawnCirclePhase.Growing, timeline.Phase);
        }

        [Test]
        public void SetHoldWhileGrowingIsCountedFromFullyOpen()
        {
            var timeline = new RespawnCircleTimeline(Grow, Shrink);
            timeline.Open();
            timeline.Tick(Grow * 0.5f);
            timeline.SetHold(1f);
            timeline.Tick(Grow * 0.5f + 0.9f);
            Assert.AreEqual(RespawnCirclePhase.Open, timeline.Phase);
            timeline.Tick(0.1f);
            Assert.AreEqual(RespawnCirclePhase.Shrinking, timeline.Phase);
        }

        [Test]
        public void SetHoldOnAnOpenCircleCountsTheTimeAlreadyOpen()
        {
            var timeline = new RespawnCircleTimeline(Grow, Shrink);
            timeline.Open();
            timeline.Tick(Grow);
            timeline.Tick(2f);
            timeline.SetHold(1.5f);
            timeline.Tick(0f);
            Assert.AreEqual(RespawnCirclePhase.Shrinking, timeline.Phase, "Already open for longer than the new hold.");
        }

        [Test]
        public void SetHoldToZeroKeepsItOpenAgain()
        {
            var timeline = Held(1f);
            timeline.Open();
            timeline.Tick(Grow);
            timeline.SetHold(0f);
            timeline.Tick(60f);
            Assert.AreEqual(RespawnCirclePhase.Open, timeline.Phase);
        }
    }
}

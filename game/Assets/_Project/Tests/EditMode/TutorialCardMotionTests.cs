using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // The pure timing of the card's loop animations: the mockup's keyframes (key press 6% / 18% / 24% of the loop,
    // mouse hold 6% / 62% / 68%, pickup bob 6 px over 1.8 s).
    public class TutorialCardMotionTests
    {
        private const float P = 2.4f;

        [TestCase(0f, 0f)]
        [TestCase(0.072f, 0.5f)] // halfway down the 0..6% ramp
        [TestCase(0.144f, 1f)]   // 6%
        [TestCase(0.288f, 1f)]   // inside the held plateau
        [TestCase(0.432f, 1f)]   // 18%
        [TestCase(0.504f, 0.5f)] // halfway up the 18..24% ramp
        [TestCase(0.576f, 0f)]   // 24%
        [TestCase(1.5f, 0f)]
        public void AKeyPressFollowsTheKeyframes(float t, float expected) =>
            Assert.AreEqual(expected, TutorialCardMotion.KeyPress(t, P, 0f), 0.001f);

        [Test]
        public void TheKeyLoopRepeats() =>
            Assert.AreEqual(1f, TutorialCardMotion.KeyPress(P * 3 + 0.3f, P, 0f), 0.001f);

        [Test]
        public void AKeyWaitsForItsDelayBeforeTheFirstPress()
        {
            Assert.AreEqual(0f, TutorialCardMotion.KeyPress(0.3f, P, 0.6f), 0.001f);
            Assert.AreEqual(1f, TutorialCardMotion.KeyPress(0.6f + 0.3f, P, 0.6f), 0.001f);
            Assert.AreEqual(1f, TutorialCardMotion.KeyPress(0.6f + P + 0.3f, P, 0.6f), 0.001f);
        }

        [Test]
        public void ADifferentPeriodScalesTheLoop()
        {
            Assert.AreEqual(1f, TutorialCardMotion.KeyPress(0.2f, 1.6f, 0f), 0.001f);
            Assert.AreEqual(0f, TutorialCardMotion.KeyPress(0.5f, 1.6f, 0f), 0.001f);
        }

        [Test]
        public void ABadPeriodNeverPresses()
        {
            Assert.AreEqual(0f, TutorialCardMotion.KeyPress(1f, 0f, 0f));
            Assert.AreEqual(0f, TutorialCardMotion.KeyPress(float.NaN, P, 0f));
        }

        [Test]
        public void ACLickFlashesLikeAKeyPress()
        {
            foreach (var t in new[] { 0f, 0.1f, 0.3f, 0.5f, 1.2f })
                Assert.AreEqual(TutorialCardMotion.KeyPress(t, P, 0f), TutorialCardMotion.MouseFlash(t, P, 0f), 0.0001f);
        }

        [TestCase(0f, 0f)]
        [TestCase(0.072f, 0.5f)]
        [TestCase(0.144f, 1f)]   // 6%
        [TestCase(1.0f, 1f)]
        [TestCase(1.488f, 1f)]   // 62%
        [TestCase(1.632f, 0f)]   // 68%
        [TestCase(2.0f, 0f)]
        public void AHeldButtonStaysLitUntilSixtyTwoPercent(float t, float expected) =>
            Assert.AreEqual(expected, TutorialCardMotion.MouseHold(t, P, 0f), 0.001f);

        [Test]
        public void TheBobStartsAndEndsAtRestAndPeaksAtSixPixelsMidLoop()
        {
            Assert.AreEqual(0f, TutorialCardMotion.Bob(0f), 0.001f);
            Assert.AreEqual(6f, TutorialCardMotion.Bob(0.9f), 0.001f);
            Assert.AreEqual(0f, TutorialCardMotion.Bob(1.8f), 0.001f);
            Assert.AreEqual(6f, TutorialCardMotion.Bob(1.8f + 0.9f), 0.001f);
        }

        [Test]
        public void TheBobEasesInAndOut()
        {
            var quarter = TutorialCardMotion.Bob(0.45f);
            Assert.AreEqual(3f, quarter, 0.001f); // symmetric ease: half way at a quarter of the loop
            Assert.Less(TutorialCardMotion.Bob(0.1f), 6f * 0.1f / 0.9f * 1.0f, "slower than linear at the start");
            Assert.AreEqual(0f, TutorialCardMotion.Bob(float.NaN));
        }
    }
}

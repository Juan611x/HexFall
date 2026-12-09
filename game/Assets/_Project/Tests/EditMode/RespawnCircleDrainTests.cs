using HexFall.World.RuneCircles;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // How long the last particles of a closed respawn circle need to fade: the longest lifetime a system can
    // produce, whatever curve mode it uses, divided by its simulation speed.
    public class RespawnCircleDrainTests
    {
        [Test]
        public void ConstantUsesTheConstant()
        {
            Assert.AreEqual(3f, RespawnCircleDrain.MaxLifetime(new ParticleSystem.MinMaxCurve(3f)), 1e-4f);
        }

        [Test]
        public void TwoConstantsUseTheLargerOne()
        {
            Assert.AreEqual(4f, RespawnCircleDrain.MaxLifetime(new ParticleSystem.MinMaxCurve(1f, 4f)), 1e-4f);
        }

        [Test]
        public void CurveUsesItsPeakTimesTheMultiplier()
        {
            var curve = new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.5f));
            Assert.AreEqual(6f, RespawnCircleDrain.MaxLifetime(new ParticleSystem.MinMaxCurve(6f, curve)), 0.05f);
        }

        [Test]
        public void TwoCurvesUseTheHigherPeakTimesTheMultiplier()
        {
            var low = AnimationCurve.Constant(0f, 1f, 0.2f);
            var high = new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1f));
            Assert.AreEqual(3f, RespawnCircleDrain.MaxLifetime(new ParticleSystem.MinMaxCurve(3f, low, high)), 0.05f);
            Assert.AreEqual(3f, RespawnCircleDrain.MaxLifetime(new ParticleSystem.MinMaxCurve(3f, high, low)), 0.05f);
        }

        [Test]
        public void DelayDividesBySimulationSpeed()
        {
            Assert.AreEqual(1f, RespawnCircleDrain.Delay(2f, 2f), 1e-4f);
            Assert.AreEqual(4f, RespawnCircleDrain.Delay(2f, 0.5f), 1e-4f);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        public void DelayIgnoresANonPositiveSpeed(float speed)
        {
            Assert.AreEqual(2f, RespawnCircleDrain.Delay(2f, speed), 1e-4f);
        }

        [Test]
        public void NoLifetimeMeansNoDelay()
        {
            Assert.AreEqual(0f, RespawnCircleDrain.Delay(0f, 1f));
            Assert.AreEqual(0f, RespawnCircleDrain.Delay(-2f, 1f));
        }
    }
}

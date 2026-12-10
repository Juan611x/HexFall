using System;
using HexFall.Tutorial;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class TutorialConditionTests
    {
        [Test]
        public void SignalCondition_IsMetOnMatchingSignal()
        {
            var condition = new SignalCondition("jump");

            condition.OnSignal(new TutorialSignal("jump"));

            Assert.IsTrue(condition.IsMet);
            Assert.AreEqual(1f, condition.Progress);
        }

        [Test]
        public void SignalCondition_IgnoresOtherIds()
        {
            var condition = new SignalCondition("jump");

            condition.OnSignal(new TutorialSignal("Jump"));
            condition.OnSignal(new TutorialSignal("move", 5f));

            Assert.IsFalse(condition.IsMet);
            Assert.AreEqual(0f, condition.Progress);
        }

        [Test]
        public void SignalCondition_AccumulatesAmounts()
        {
            var condition = new SignalCondition("move", 3f);

            condition.OnSignal(new TutorialSignal("move", 1.2f));
            condition.OnSignal(new TutorialSignal("move", 1.2f));
            Assert.IsFalse(condition.IsMet);
            Assert.AreEqual(0.8f, condition.Progress, 1e-5f);

            condition.OnSignal(new TutorialSignal("move", 0.6f));
            Assert.IsTrue(condition.IsMet);
            Assert.AreEqual(1f, condition.Progress, 1e-5f);
        }

        [Test]
        public void SignalCondition_ProgressIsClamped()
        {
            var condition = new SignalCondition("move", 2f);

            condition.OnSignal(new TutorialSignal("move", 10f));

            Assert.AreEqual(1f, condition.Progress);
        }

        [Test]
        public void SignalCondition_ResetClearsProgress()
        {
            var condition = new SignalCondition("jump");
            condition.OnSignal(new TutorialSignal("jump"));

            condition.Reset();

            Assert.IsFalse(condition.IsMet);
            Assert.AreEqual(0f, condition.Progress);
        }

        [Test]
        public void SignalCondition_IgnoresTime()
        {
            var condition = new SignalCondition("jump");

            condition.Tick(100f);

            Assert.IsFalse(condition.IsMet);
        }

        [Test]
        public void SignalCondition_RejectsInvalidArguments()
        {
            Assert.Throws<ArgumentException>(() => new SignalCondition(null));
            Assert.Throws<ArgumentException>(() => new SignalCondition(""));
            Assert.Throws<ArgumentException>(() => new SignalCondition("jump", 0f));
            Assert.Throws<ArgumentException>(() => new SignalCondition("jump", -1f));
        }

        [Test]
        public void TutorialSignal_AmountDefaultsToOne()
        {
            Assert.AreEqual(1f, new TutorialSignal("jump").Amount);
        }

        [Test]
        public void DelayCondition_IsMetAfterAccumulatedTime()
        {
            var condition = new DelayCondition(2f);

            condition.Tick(0.5f);
            condition.Tick(1f);
            Assert.IsFalse(condition.IsMet);
            Assert.AreEqual(0.75f, condition.Progress, 1e-5f);

            condition.Tick(0.5f);
            Assert.IsTrue(condition.IsMet);
            Assert.AreEqual(1f, condition.Progress);
        }

        [Test]
        public void DelayCondition_IgnoresSignals()
        {
            var condition = new DelayCondition(1f);

            condition.OnSignal(new TutorialSignal("jump", 100f));

            Assert.IsFalse(condition.IsMet);
        }

        [Test]
        public void DelayCondition_ResetRestartsTheClock()
        {
            var condition = new DelayCondition(1f);
            condition.Tick(2f);

            condition.Reset();

            Assert.IsFalse(condition.IsMet);
        }

        [Test]
        public void DelayCondition_ZeroSecondsIsMetImmediately()
        {
            var condition = new DelayCondition(0f);

            Assert.IsTrue(condition.IsMet);
            Assert.AreEqual(1f, condition.Progress);
        }

        [Test]
        public void DelayCondition_RejectsNegativeSeconds()
        {
            Assert.Throws<ArgumentException>(() => new DelayCondition(-1f));
        }

        [Test]
        public void DelayCondition_RejectsNonFiniteSeconds()
        {
            Assert.Throws<ArgumentException>(() => new DelayCondition(float.NaN));
            Assert.Throws<ArgumentException>(() => new DelayCondition(float.PositiveInfinity));
            Assert.Throws<ArgumentException>(() => new DelayCondition(float.NegativeInfinity));
        }

        [Test]
        public void DelayCondition_IgnoresInvalidTicks()
        {
            var condition = new DelayCondition(2f);
            condition.Tick(1f);

            condition.Tick(float.NaN);
            condition.Tick(float.PositiveInfinity);
            condition.Tick(float.NegativeInfinity);
            condition.Tick(-5f);

            Assert.IsFalse(condition.IsMet);
            Assert.AreEqual(0.5f, condition.Progress, 1e-5f);
        }

        [Test]
        public void SignalCondition_IgnoresInvalidAmounts()
        {
            var condition = new SignalCondition("move", 2f);
            condition.OnSignal(new TutorialSignal("move", 1f));

            condition.OnSignal(new TutorialSignal("move", float.NaN));
            condition.OnSignal(new TutorialSignal("move", float.PositiveInfinity));
            condition.OnSignal(new TutorialSignal("move", float.NegativeInfinity));
            condition.OnSignal(new TutorialSignal("move", -3f));

            Assert.IsFalse(condition.IsMet);
            Assert.AreEqual(0.5f, condition.Progress, 1e-5f);
        }

        [Test]
        public void SignalCondition_ZeroAmountIsHarmless()
        {
            var condition = new SignalCondition("move", 2f);

            condition.OnSignal(new TutorialSignal("move", 0f));

            Assert.IsFalse(condition.IsMet);
            Assert.AreEqual(0f, condition.Progress);
        }
    }
}

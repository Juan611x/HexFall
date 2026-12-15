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

        [Test]
        public void SignalCondition_ExposesAccumulatedRequiredAndIds()
        {
            var condition = new SignalCondition("move", 10f);

            condition.OnSignal(new TutorialSignal("move", 2.5f));

            Assert.AreEqual(2.5f, condition.Accumulated, 1e-5f);
            Assert.AreEqual(10f, condition.Required);
            CollectionAssert.AreEqual(new[] { "move" }, condition.SignalIds);
        }

        [Test]
        public void SignalCondition_AccumulatedStopsAtRequired()
        {
            var condition = new SignalCondition("move", 10f);

            condition.OnSignal(new TutorialSignal("move", 11f));

            Assert.AreEqual(10f, condition.Accumulated);
            Assert.IsTrue(condition.IsMet);
        }

        [Test]
        public void SignalCondition_ResetClearsAccumulated()
        {
            var condition = new SignalCondition("move", 10f);
            condition.OnSignal(new TutorialSignal("move", 4f));

            condition.Reset();

            Assert.AreEqual(0f, condition.Accumulated);
        }

        [Test]
        public void SignalCondition_AnyAcceptedIdCountsTowardTheSameAmount()
        {
            var condition = new SignalCondition(new[] { "climb_up", "climb_over" }, 2f);

            condition.OnSignal(new TutorialSignal("climb_up"));
            Assert.IsFalse(condition.IsMet);
            condition.OnSignal(new TutorialSignal("climb_over"));

            Assert.IsTrue(condition.IsMet);
            Assert.AreEqual(2f, condition.Accumulated);
            CollectionAssert.AreEqual(new[] { "climb_up", "climb_over" }, condition.SignalIds);
        }

        [Test]
        public void SignalCondition_MultiIdStillIgnoresOtherIds()
        {
            var condition = new SignalCondition(new[] { "a", "b" }, 1f);

            condition.OnSignal(new TutorialSignal("c"));

            Assert.IsFalse(condition.IsMet);
        }

        [Test]
        public void SignalCondition_RejectsBadIdLists()
        {
            Assert.Throws<ArgumentNullException>(() => new SignalCondition((string[])null, 1f));
            Assert.Throws<ArgumentException>(() => new SignalCondition(new string[0], 1f));
            Assert.Throws<ArgumentException>(() => new SignalCondition(new[] { "a", null }, 1f));
            Assert.Throws<ArgumentException>(() => new SignalCondition(new[] { "a", "" }, 1f));
            Assert.Throws<ArgumentException>(() => new SignalCondition(new[] { "a" }, 0f));
        }

        [Test]
        public void AllOfCondition_NeedsEveryObjectiveInAnyOrder()
        {
            var condition = new AllOfCondition(new ITutorialCondition[]
            {
                new SignalCondition("pickup"), new SignalCondition("hit")
            });

            condition.OnSignal(new TutorialSignal("hit"));
            Assert.IsFalse(condition.IsMet);
            Assert.AreEqual(0.5f, condition.Progress, 1e-5f);
            condition.OnSignal(new TutorialSignal("pickup"));

            Assert.IsTrue(condition.IsMet);
            Assert.AreEqual(1f, condition.Progress);
        }

        [Test]
        public void AllOfCondition_AMetObjectiveStaysMet()
        {
            var first = new SignalCondition("move", 2f);
            var condition = new AllOfCondition(new ITutorialCondition[] { first, new SignalCondition("hit") });
            condition.OnSignal(new TutorialSignal("move", 2f));

            condition.OnSignal(new TutorialSignal("move", 5f));

            Assert.AreEqual(2f, first.Accumulated);
            Assert.IsTrue(first.IsMet);
        }

        [Test]
        public void AllOfCondition_TickReachesTimedObjectives()
        {
            var condition = new AllOfCondition(new ITutorialCondition[]
            {
                new DelayCondition(1f), new SignalCondition("hit")
            });

            condition.Tick(1f);
            condition.OnSignal(new TutorialSignal("hit"));

            Assert.IsTrue(condition.IsMet);
        }

        [Test]
        public void AllOfCondition_ResetResetsEveryObjective()
        {
            var condition = new AllOfCondition(new ITutorialCondition[]
            {
                new SignalCondition("a"), new SignalCondition("b")
            });
            condition.OnSignal(new TutorialSignal("a"));
            condition.OnSignal(new TutorialSignal("b"));

            condition.Reset();

            Assert.IsFalse(condition.IsMet);
            Assert.AreEqual(0f, condition.Progress);
        }

        [Test]
        public void AllOfCondition_ExposesObjectivesInOrder()
        {
            var a = new SignalCondition("a");
            var b = new SignalCondition("b");

            var condition = new AllOfCondition(new ITutorialCondition[] { a, b });

            Assert.AreEqual(2, condition.Objectives.Count);
            Assert.AreSame(a, condition.Objectives[0]);
            Assert.AreSame(b, condition.Objectives[1]);
        }

        [Test]
        public void AllOfCondition_RejectsBadObjectives()
        {
            Assert.Throws<ArgumentNullException>(() => new AllOfCondition(null));
            Assert.Throws<ArgumentException>(() => new AllOfCondition(new ITutorialCondition[0]));
            Assert.Throws<ArgumentException>(() => new AllOfCondition(new ITutorialCondition[] { null }));
        }
    }
}

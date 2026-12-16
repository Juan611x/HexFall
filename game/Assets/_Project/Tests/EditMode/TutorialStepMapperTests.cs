using HexFall.Tutorial;
using HexFall.Tutorial.Runtime;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class TutorialStepMapperTests
    {
        private static TutorialStepEntry Signal(string id, string message, string signal, float amount = 1f) =>
            new TutorialStepEntry { id = id, message = message, signalId = signal, requiredAmount = amount };

        private static TutorialObjectiveEntry Objective(string signal, float amount = 1f) =>
            new TutorialObjectiveEntry { text = "o", signalId = signal, requiredAmount = amount };

        [Test]
        public void ASignalEntryBecomesAStepThatCompletesOnThatSignalAmount()
        {
            var steps = TutorialStepMapper.ToSteps(new[] { Signal("jump", "Jump!", "jump", 2f) });
            var step = steps[0];
            Assert.AreEqual("jump", step.Id);
            Assert.AreEqual("Jump!", step.Message);
            step.Condition.OnSignal(new TutorialSignal("jump", 1f));
            Assert.IsFalse(step.Condition.IsMet);
            step.Condition.OnSignal(new TutorialSignal("jump", 1f));
            Assert.IsTrue(step.Condition.IsMet);
        }

        [Test]
        public void AnEntryWithoutASignalBecomesADelayStep()
        {
            var entry = new TutorialStepEntry { id = "wait", message = "Wait", signalId = "", delaySeconds = 3f };
            var step = TutorialStepMapper.ToSteps(new[] { entry })[0];
            step.Condition.Tick(2f);
            Assert.IsFalse(step.Condition.IsMet);
            step.Condition.Tick(1f);
            Assert.IsTrue(step.Condition.IsMet);
        }

        [Test]
        public void OrderIsKept()
        {
            var steps = TutorialStepMapper.ToSteps(new[] { Signal("a", "A", "x"), Signal("b", "B", "y") });
            Assert.AreEqual("a", steps[0].Id);
            Assert.AreEqual("b", steps[1].Id);
        }

        [Test]
        public void ANullMessageBecomesEmpty()
        {
            var step = TutorialStepMapper.ToSteps(new[] { Signal("a", null, "x") })[0];
            Assert.AreEqual("", step.Message);
        }

        [Test]
        public void ANullListIsRejected() =>
            Assert.Throws<System.ArgumentNullException>(() => TutorialStepMapper.ToSteps(null));

        [Test]
        public void ANullEntryIsRejected() =>
            Assert.Throws<System.ArgumentException>(() => TutorialStepMapper.ToSteps(new TutorialStepEntry[] { null }));

        [Test]
        public void AnInvalidEntryIsRejectedByTheDomain()
        {
            Assert.Throws<System.ArgumentException>(() => TutorialStepMapper.ToSteps(new[] { Signal("", "m", "x") }));
            Assert.Throws<System.ArgumentException>(() => TutorialStepMapper.ToSteps(new[] { Signal("a", "m", "x", 0f) }));
        }

        [Test]
        public void SeveralSignalIdsFeedTheSameTotal()
        {
            var condition = (SignalCondition)TutorialStepMapper.ToSteps(new[] { Signal("climb", "m", "climb_up|climb_over", 2f) })[0].Condition;
            condition.OnSignal(new TutorialSignal("climb_up", 1f));
            Assert.IsFalse(condition.IsMet);
            condition.OnSignal(new TutorialSignal("climb_over", 1f));
            Assert.IsTrue(condition.IsMet);
        }

        [Test]
        public void SignalIdPartsAreTrimmedAndEmptyPartsIgnored()
        {
            CollectionAssert.AreEqual(new[] { "a", "b" }, TutorialStepMapper.ParseSignalIds(" a | |b|"));
            CollectionAssert.AreEqual(new[] { "x" }, TutorialStepMapper.ParseSignalIds("x"));
            Assert.AreEqual(0, TutorialStepMapper.ParseSignalIds(null).Count);
            Assert.AreEqual(0, TutorialStepMapper.ParseSignalIds("").Count);
        }

        [Test]
        public void ASignalIdOfOnlySeparatorsIsRejected() =>
            Assert.Throws<System.ArgumentException>(() => TutorialStepMapper.ToSteps(new[] { Signal("a", "m", " | ") }));

        [Test]
        public void ObjectivesBecomeAnAllOfConditionOfSignalConditions()
        {
            var entry = Signal("fire", "m", "ignored");
            entry.objectives.Add(Objective("pickup"));
            entry.objectives.Add(Objective("hit|hit_alt", 2f));
            var all = (AllOfCondition)TutorialStepMapper.ToSteps(new[] { entry })[0].Condition;

            Assert.AreEqual(2, all.Objectives.Count);
            var second = (SignalCondition)all.Objectives[1];
            Assert.AreEqual(2f, second.Required);
            CollectionAssert.AreEqual(new[] { "hit", "hit_alt" }, second.SignalIds);
            all.OnSignal(new TutorialSignal("hit_alt", 2f));
            Assert.IsFalse(all.IsMet);
            all.OnSignal(new TutorialSignal("pickup", 1f));
            Assert.IsTrue(all.IsMet);
        }

        [Test]
        public void AnObjectiveWithoutASignalIsRejected()
        {
            var entry = Signal("fire", "m", "");
            entry.objectives.Add(Objective(""));
            Assert.Throws<System.ArgumentException>(() => TutorialStepMapper.ToSteps(new[] { entry }));
        }

        [Test]
        public void ANullObjectiveIsRejected()
        {
            var entry = Signal("fire", "m", "");
            entry.objectives.Add(null);
            Assert.Throws<System.ArgumentException>(() => TutorialStepMapper.ToSteps(new[] { entry }));
        }

        [Test]
        public void AnEntryHasNoObjectivesByDefault() =>
            Assert.AreEqual(0, new TutorialStepEntry().objectives.Count);

        [TestCase("   ")]
        [TestCase("\t")]
        public void AWhitespaceOnlySignalIdBecomesADelayStep(string signalId)
        {
            var entry = new TutorialStepEntry { id = "wait", message = "Wait", signalId = signalId, delaySeconds = 3f };
            var step = TutorialStepMapper.ToSteps(new[] { entry })[0];
            Assert.IsInstanceOf<DelayCondition>(step.Condition);
            step.Condition.Tick(3f);
            Assert.IsTrue(step.Condition.IsMet);
        }

        [Test]
        public void HasSignalIsFalseForNullEmptyAndWhitespaceIds()
        {
            Assert.IsFalse(TutorialStepMapper.HasSignal(null));
            Assert.IsFalse(TutorialStepMapper.HasSignal(""));
            Assert.IsFalse(TutorialStepMapper.HasSignal("  "));
            Assert.IsTrue(TutorialStepMapper.HasSignal("jump"));
            Assert.IsTrue(TutorialStepMapper.HasSignal(" jump | climb_up "));
        }

        [Test]
        public void TheEndDelayIsPassedToTheStep()
        {
            var entry = Signal("a", "A", "x");
            entry.endDelaySeconds = 2f;
            Assert.AreEqual(2f, TutorialStepMapper.ToSteps(new[] { entry })[0].EndDelaySeconds);
            Assert.AreEqual(0f, TutorialStepMapper.ToSteps(new[] { Signal("b", "B", "y") })[0].EndDelaySeconds);
        }
    }
}

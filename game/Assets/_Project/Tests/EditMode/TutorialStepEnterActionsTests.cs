using HexFall.Tutorial;
using HexFall.Tutorial.Runtime;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // A step carries the environment actions it runs when it starts; the mapper copies them from the authored entry.
    public class TutorialStepEnterActionsTests
    {
        private static TutorialStep StepWith(params string[] actions) =>
            new TutorialStep("s", "m", new DelayCondition(1f), actions);

        [Test]
        public void AStepWithoutActionsHasAnEmptyList()
        {
            var step = new TutorialStep("s", "m", new DelayCondition(1f));
            Assert.IsNotNull(step.EnterActions);
            Assert.AreEqual(0, step.EnterActions.Count);
        }

        [Test]
        public void ANullActionListBecomesEmpty()
        {
            var step = new TutorialStep("s", "m", new DelayCondition(1f), null);
            Assert.IsNotNull(step.EnterActions);
            Assert.AreEqual(0, step.EnterActions.Count);
        }

        [Test]
        public void NullAndBlankActionsAreDropped()
        {
            var step = StepWith(null, "show:a", "", "   ", "hide:b");
            CollectionAssert.AreEqual(new[] { "show:a", "hide:b" }, step.EnterActions);
        }

        [Test]
        public void ActionsKeepTheirOrder()
        {
            var step = StepWith("hide:a", "show:b");
            Assert.AreEqual(2, step.EnterActions.Count);
            Assert.AreEqual("hide:a", step.EnterActions[0]);
            Assert.AreEqual("show:b", step.EnterActions[1]);
        }

        [Test]
        public void TheStepKeepsACopyOfTheActions()
        {
            var actions = new[] { "show:a" };
            var step = StepWith(actions);
            actions[0] = "show:changed";
            Assert.AreEqual("show:a", step.EnterActions[0]);
        }

        [Test]
        public void AnEntryHasNoActionsOrCardIdByDefault()
        {
            var entry = new TutorialStepEntry();
            Assert.IsNotNull(entry.enterActions);
            Assert.AreEqual(0, entry.enterActions.Count);
            Assert.IsTrue(string.IsNullOrEmpty(entry.cardId));
        }

        [Test]
        public void TheMapperPassesTrimmedNonEmptyActions()
        {
            var entry = new TutorialStepEntry
            {
                id = "a", message = "A", signalId = "x",
                enterActions = new System.Collections.Generic.List<string> { " show:a ", "", "   ", null, "drain_shield" },
            };
            var step = TutorialStepMapper.ToSteps(new[] { entry })[0];
            Assert.AreEqual(2, step.EnterActions.Count);
            Assert.AreEqual("show:a", step.EnterActions[0]);
            Assert.AreEqual("drain_shield", step.EnterActions[1]);
        }

        [Test]
        public void TheMapperToleratesANullActionList()
        {
            var entry = new TutorialStepEntry { id = "a", message = "A", signalId = "x", enterActions = null };
            var step = TutorialStepMapper.ToSteps(new[] { entry })[0];
            Assert.AreEqual(0, step.EnterActions.Count);
        }
    }
}

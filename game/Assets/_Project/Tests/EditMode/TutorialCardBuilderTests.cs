using System.Collections.Generic;
using System.Globalization;
using HexFall.Tutorial;
using HexFall.Tutorial.Runtime;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // Builds the HUD card for each kind of step: counter, pips, objectives, amount bar, done and complete.
    public class TutorialCardBuilderTests
    {
        // 0 move (amount), 1 crouch, 2 info, 3 fire (two objectives), 4 refill. Four steps count: the info step does not.
        private static List<TutorialStepEntry> Entries()
        {
            var fire = new TutorialStepEntry
            {
                id = "fire", title = "Fire spell", message = "Pick up [E]", note = "Hold to charge",
                accent = TutorialAccent.Fire, signalId = "",
            };
            fire.objectives.Add(new TutorialObjectiveEntry { text = "Pick up the orb", signalId = "spell_pickup:fire", icon = TutorialObjectiveIcon.OrbFire });
            fire.objectives.Add(new TutorialObjectiveEntry { text = "Hit the dummy", signalId = "dummy_hit:fire" });
            return new List<TutorialStepEntry>
            {
                new TutorialStepEntry
                {
                    id = "move", title = "Move", message = "Use *W A S D*", signalId = "move", requiredAmount = 10f,
                    picture = TutorialPicture.WasdKeys, amountLabel = "Distance", amountUnit = "m",
                },
                new TutorialStepEntry { id = "crouch", title = "Crouch", message = "Press [C]", signalId = "crouch" },
                new TutorialStepEntry { id = "dummy", title = "Training dummy", message = "Look", signalId = "", delaySeconds = 4f, picture = TutorialPicture.Dummy },
                fire,
                new TutorialStepEntry { id = "refill", title = "Refill", message = "Refill", signalId = "shield_refill", picture = TutorialPicture.ShieldRefill },
            };
        }

        private static TutorialSequence SequenceOf(List<TutorialStepEntry> entries) =>
            new TutorialSequence(TutorialStepMapper.ToSteps(entries));

        // Feeds a step's condition directly, so a card can be built for any step without running the sequence.
        private static void Complete(TutorialSequence sequence, int index)
        {
            var condition = sequence.StepAt(index).Condition;
            if (condition is DelayCondition) condition.Tick(100f);
            else if (condition is SignalCondition signal) condition.OnSignal(new TutorialSignal(signal.SignalIds[0], signal.Required));
            else
                foreach (var objective in ((AllOfCondition)condition).Objectives)
                {
                    var each = (SignalCondition)objective;
                    objective.OnSignal(new TutorialSignal(each.SignalIds[0], each.Required));
                }
        }

        [Test]
        public void OnlyStepsWithASignalOrObjectivesAreCounted() =>
            Assert.AreEqual(4, TutorialCardBuilder.CountedSteps(Entries()));

        [Test]
        public void AnAmountStepShowsItsCounterTitleMessagePictureAndBar()
        {
            var entries = Entries();
            var sequence = SequenceOf(entries);
            var card = TutorialCardBuilder.StepCard(entries, sequence, 0);

            Assert.AreEqual(TutorialCardState.Active, card.State);
            Assert.AreEqual("Tutorial", card.Eyebrow);
            Assert.AreEqual("1 / 4", card.Counter);
            Assert.AreEqual("Move", card.Title);
            Assert.AreEqual("Use *W A S D*", card.Message);
            Assert.AreEqual("", card.Note);
            Assert.AreEqual(TutorialPicture.WasdKeys, card.Picture);
            Assert.IsFalse(card.Wide);
            Assert.AreEqual(0, card.Objectives.Count);
            Assert.IsTrue(card.HasAmount);
            Assert.AreEqual("Distance", card.AmountLabel);
            Assert.AreEqual("0.0 / 10 m", card.AmountText);
            Assert.AreEqual(0f, card.AmountFill01);
            Assert.IsFalse(card.HasTimer);
        }

        [Test]
        public void TheAmountFollowsTheAccumulatedSignal()
        {
            var entries = Entries();
            var sequence = SequenceOf(entries);
            sequence.StepAt(0).Condition.OnSignal(new TutorialSignal("move", 6f));
            var card = TutorialCardBuilder.StepCard(entries, sequence, 0);
            Assert.AreEqual("6.0 / 10 m", card.AmountText);
            Assert.AreEqual(0.6f, card.AmountFill01, 1e-4f);
        }

        [Test]
        public void AFractionalRequirementKeepsItsDecimal()
        {
            var entries = Entries();
            entries[0].requiredAmount = 2.5f;
            var card = TutorialCardBuilder.StepCard(entries, SequenceOf(entries), 0);
            Assert.AreEqual("0.0 / 2.5 m", card.AmountText);
        }

        [Test]
        public void TheAmountTextIgnoresTheCurrentCulture()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                var entries = Entries();
                entries[0].requiredAmount = 2.5f;
                var card = TutorialCardBuilder.StepCard(entries, SequenceOf(entries), 0);
                Assert.AreEqual("0.0 / 2.5 m", card.AmountText);
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        [Test]
        public void AStepWithoutAnAmountUnitHasNoBar()
        {
            var entries = Entries();
            var card = TutorialCardBuilder.StepCard(entries, SequenceOf(entries), 1);
            Assert.AreEqual("2 / 4", card.Counter);
            Assert.IsFalse(card.HasAmount);
        }

        [Test]
        public void AnInfoStepShowsIntroATimerAndTheNextCountedPip()
        {
            var entries = Entries();
            var sequence = SequenceOf(entries);
            sequence.StepAt(2).Condition.Tick(1f);
            var card = TutorialCardBuilder.StepCard(entries, sequence, 2);

            Assert.AreEqual("Intro", card.Counter);
            Assert.IsTrue(card.HasTimer);
            Assert.AreEqual(0.25f, card.TimerFill01, 1e-4f);
            Assert.IsFalse(card.HasAmount);
            Assert.AreEqual(TutorialPicture.Dummy, card.Picture);
            Assert.AreEqual(4, card.PipCount);
            Assert.AreEqual(2, card.PipsDone);
            Assert.AreEqual(2, card.PipCurrent);
        }

        [Test]
        public void AnObjectivesStepIsWideAndListsItsObjectivesWithTheirDoneState()
        {
            var entries = Entries();
            var sequence = SequenceOf(entries);
            sequence.StepAt(3).Condition.OnSignal(new TutorialSignal("dummy_hit:fire", 1f));
            var card = TutorialCardBuilder.StepCard(entries, sequence, 3);

            Assert.AreEqual("3 / 4", card.Counter);
            Assert.IsTrue(card.Wide);
            Assert.AreEqual(TutorialAccent.Fire, card.TitleAccent);
            Assert.AreEqual("Hold to charge", card.Note);
            Assert.AreEqual(2, card.Objectives.Count);
            Assert.AreEqual("Pick up the orb", card.Objectives[0].Text);
            Assert.AreEqual(TutorialObjectiveIcon.OrbFire, card.Objectives[0].Icon);
            Assert.IsFalse(card.Objectives[0].Done);
            Assert.AreEqual("Hit the dummy", card.Objectives[1].Text);
            Assert.IsTrue(card.Objectives[1].Done);
            Assert.IsFalse(card.HasAmount);
            Assert.AreEqual(2, card.PipsDone);
            Assert.AreEqual(2, card.PipCurrent);
        }

        [Test]
        public void ALaterStepHasMorePipsDone()
        {
            var entries = Entries();
            var card = TutorialCardBuilder.StepCard(entries, SequenceOf(entries), 4);
            Assert.AreEqual("4 / 4", card.Counter);
            Assert.AreEqual(3, card.PipsDone);
            Assert.AreEqual(3, card.PipCurrent);
        }

        [Test]
        public void ADoneCardKeepsTheStepAndAdvancesThePips()
        {
            var entries = Entries();
            var sequence = SequenceOf(entries);
            Complete(sequence, 0);
            var card = TutorialCardBuilder.DoneCard(entries, sequence, 0);

            Assert.AreEqual(TutorialCardState.Done, card.State);
            Assert.AreEqual("Done", card.Eyebrow);
            Assert.AreEqual("1 / 4", card.Counter);
            Assert.AreEqual("Move", card.Title);
            Assert.AreEqual("10.0 / 10 m", card.AmountText);
            Assert.AreEqual(1f, card.AmountFill01);
            Assert.AreEqual(4, card.PipCount);
            Assert.AreEqual(1, card.PipsDone);
            Assert.AreEqual(1, card.PipCurrent);
        }

        [Test]
        public void ADoneCardBeforeAnInfoStepPointsTheCurrentPipPastIt()
        {
            var entries = Entries();
            var sequence = SequenceOf(entries);
            Complete(sequence, 1);
            var card = TutorialCardBuilder.DoneCard(entries, sequence, 1);
            Assert.AreEqual(2, card.PipsDone);
            Assert.AreEqual(2, card.PipCurrent);
        }

        [Test]
        public void TheLastDoneCardHasNoCurrentPip()
        {
            var entries = Entries();
            var sequence = SequenceOf(entries);
            Complete(sequence, 4);
            var card = TutorialCardBuilder.DoneCard(entries, sequence, 4);
            Assert.AreEqual("4 / 4", card.Counter);
            Assert.AreEqual(4, card.PipsDone);
            Assert.AreEqual(-1, card.PipCurrent);
        }

        [Test]
        public void ADoneObjectivesCardShowsEveryObjectiveDone()
        {
            var entries = Entries();
            var sequence = SequenceOf(entries);
            Complete(sequence, 3);
            var card = TutorialCardBuilder.DoneCard(entries, sequence, 3);
            Assert.IsTrue(card.Objectives[0].Done);
            Assert.IsTrue(card.Objectives[1].Done);
        }

        [Test]
        public void TheCompleteCardShowsTheCheckTitleMessageAndAllPipsDone()
        {
            var card = TutorialCardBuilder.CompleteCard(Entries(), "Tutorial complete", "You are ready.");

            Assert.AreEqual(TutorialCardState.Complete, card.State);
            Assert.AreEqual("Tutorial", card.Eyebrow);
            Assert.AreEqual("4 / 4", card.Counter);
            Assert.AreEqual(TutorialPicture.Check, card.Picture);
            Assert.AreEqual("Tutorial complete", card.Title);
            Assert.AreEqual("You are ready.", card.Message);
            Assert.AreEqual(4, card.PipCount);
            Assert.AreEqual(4, card.PipsDone);
            Assert.AreEqual(-1, card.PipCurrent);
            Assert.IsFalse(card.HasAmount);
            Assert.IsFalse(card.HasTimer);
        }

        [Test]
        public void ANullTitleOrMessageBecomesEmpty()
        {
            var card = TutorialCardBuilder.CompleteCard(Entries(), null, null);
            Assert.AreEqual("", card.Title);
            Assert.AreEqual("", card.Message);
        }

        [Test]
        public void BadArgumentsAreRejected()
        {
            var entries = Entries();
            var sequence = SequenceOf(entries);
            Assert.Throws<System.ArgumentNullException>(() => TutorialCardBuilder.StepCard(null, sequence, 0));
            Assert.Throws<System.ArgumentNullException>(() => TutorialCardBuilder.StepCard(entries, null, 0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => TutorialCardBuilder.StepCard(entries, sequence, 5));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => TutorialCardBuilder.DoneCard(entries, sequence, -1));
            Assert.Throws<System.ArgumentNullException>(() => TutorialCardBuilder.CompleteCard(null, "t", "m"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void ANoSignalEntryIsAnInfoStepNotCounted(string signalId)
        {
            var info = new TutorialStepEntry { id = "info", title = "Info", signalId = signalId, delaySeconds = 4f };
            Assert.IsFalse(TutorialCardBuilder.IsCounted(info));
            Assert.AreEqual(0, TutorialCardBuilder.CountedSteps(new List<TutorialStepEntry> { info }));
        }

        [Test]
        public void AWhitespaceSignalIdStepBuildsAnIntroCardWithATimer()
        {
            var entries = Entries();
            entries[2].signalId = "  ";
            var card = TutorialCardBuilder.StepCard(entries, SequenceOf(entries), 2);
            Assert.AreEqual("Intro", card.Counter);
            Assert.IsTrue(card.HasTimer);
        }
    }
}

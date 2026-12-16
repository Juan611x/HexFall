using System.Collections.Generic;
using HexFall.Tutorial;
using HexFall.Tutorial.Runtime;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // Consecutive entries with the same non-empty cardId form one HUD card: one counter number, one pip and one
    // done card after the group's last step. An empty cardId is a card of its own.
    public class TutorialCardGroupTests
    {
        private sealed class FakeView : ITutorialCardView
        {
            public TutorialCardModel Card;
            public void ShowCard(TutorialCardModel card) => Card = card;
            public void HideCard() => Card = null;
        }

        private static TutorialStepEntry Signal(string id, string cardId = null) =>
            new TutorialStepEntry { id = id, title = id.ToUpperInvariant(), message = "m " + id, signalId = id, cardId = cardId };

        private static TutorialStepEntry Info(string id, string cardId = null) =>
            new TutorialStepEntry { id = id, title = id.ToUpperInvariant(), message = "m " + id, signalId = "", delaySeconds = 1f, cardId = cardId };

        private static TutorialSequence SequenceOf(List<TutorialStepEntry> entries) =>
            new TutorialSequence(TutorialStepMapper.ToSteps(entries));

        // a, then b and c on one card, then d.
        private static List<TutorialStepEntry> Grouped() => new List<TutorialStepEntry>
        {
            Signal("a"), Signal("b", "bc"), Signal("c", "bc"), Signal("d"),
        };

        [Test]
        public void ASharedCardIdCountsAsOneCard() =>
            Assert.AreEqual(3, TutorialCardBuilder.CountedSteps(Grouped()));

        [Test]
        public void EmptyCardIdsEachCountAsTheirOwnCard()
        {
            var entries = new List<TutorialStepEntry> { Signal("a", ""), Signal("b", ""), Signal("c", null) };
            Assert.AreEqual(3, TutorialCardBuilder.CountedSteps(entries));
        }

        [Test]
        public void ASameCardIdThatIsNotConsecutiveIsAnotherCard()
        {
            var entries = new List<TutorialStepEntry> { Signal("a", "x"), Signal("b"), Signal("c", "x") };
            Assert.AreEqual(3, TutorialCardBuilder.CountedSteps(entries));
        }

        [Test]
        public void AGroupWithAnInfoEntryAndACountedOneIsCountedOnce()
        {
            var entries = new List<TutorialStepEntry> { Info("a", "g"), Signal("b", "g"), Signal("c") };
            Assert.AreEqual(2, TutorialCardBuilder.CountedSteps(entries));
        }

        [Test]
        public void AGroupOfOnlyInfoEntriesIsNotCounted()
        {
            var entries = new List<TutorialStepEntry> { Info("a", "g"), Info("b", "g"), Signal("c") };
            Assert.AreEqual(1, TutorialCardBuilder.CountedSteps(entries));
        }

        [Test]
        public void EveryEntryOfAGroupShowsTheSameNumberAndPips()
        {
            var entries = Grouped();
            var sequence = SequenceOf(entries);
            var first = TutorialCardBuilder.StepCard(entries, sequence, 1);
            var second = TutorialCardBuilder.StepCard(entries, sequence, 2);
            Assert.AreEqual("2 / 3", first.Counter);
            Assert.AreEqual("2 / 3", second.Counter);
            Assert.AreEqual(3, first.PipCount);
            Assert.AreEqual(1, first.PipsDone);
            Assert.AreEqual(1, second.PipsDone);
            Assert.AreEqual(1, second.PipCurrent);
        }

        [Test]
        public void TheShownCardUsesTheCurrentEntrysFields()
        {
            var entries = Grouped();
            var sequence = SequenceOf(entries);
            Assert.AreEqual("B", TutorialCardBuilder.StepCard(entries, sequence, 1).Title);
            Assert.AreEqual("C", TutorialCardBuilder.StepCard(entries, sequence, 2).Title);
        }

        [Test]
        public void AStepAfterAGroupNumbersByCards()
        {
            var entries = Grouped();
            var sequence = SequenceOf(entries);
            var card = TutorialCardBuilder.StepCard(entries, sequence, 3);
            Assert.AreEqual("3 / 3", card.Counter);
            Assert.AreEqual(2, card.PipsDone);
        }

        [Test]
        public void TheDoneCardOfAGroupAdvancesItsPipOnce()
        {
            var entries = Grouped();
            var sequence = SequenceOf(entries);
            var done = TutorialCardBuilder.DoneCard(entries, sequence, 2);
            Assert.AreEqual(TutorialCardState.Done, done.State);
            Assert.AreEqual(2, done.PipsDone);
            Assert.AreEqual("2 / 3", done.Counter);
        }

        [Test]
        public void TheCompleteCardCountsCards()
        {
            var card = TutorialCardBuilder.CompleteCard(Grouped(), "Done", "Ready");
            Assert.AreEqual(3, card.PipCount);
            Assert.AreEqual(3, card.PipsDone);
            Assert.AreEqual("3 / 3", card.Counter);
        }

        [Test]
        public void InsideAGroupTheNextEntryIsShownAtOnce()
        {
            var view = new FakeView();
            var entries = new List<TutorialStepEntry> { Signal("b", "bc"), Signal("c", "bc"), Signal("d") };
            var sequence = SequenceOf(entries);
            using (new TutorialCardPresenter(sequence, entries, view, "Done", "Ready", 0.5f))
            {
                sequence.Start();
                sequence.Raise(new TutorialSignal("b"));
                Assert.AreEqual(TutorialCardState.Active, view.Card.State);
                Assert.AreEqual("C", view.Card.Title);
                Assert.AreEqual("1 / 2", view.Card.Counter);
            }
        }

        [Test]
        public void TheLastStepOfAGroupShowsTheDoneCardThenTheNextCard()
        {
            var view = new FakeView();
            var entries = new List<TutorialStepEntry> { Signal("b", "bc"), Signal("c", "bc"), Signal("d") };
            var sequence = SequenceOf(entries);
            using (var presenter = new TutorialCardPresenter(sequence, entries, view, "Done", "Ready", 0.5f))
            {
                sequence.Start();
                sequence.Raise(new TutorialSignal("b"));
                sequence.Raise(new TutorialSignal("c"));
                Assert.AreEqual(TutorialCardState.Done, view.Card.State);
                Assert.AreEqual("C", view.Card.Title);
                Assert.AreEqual(1, view.Card.PipsDone);

                presenter.Tick(0.5f);
                Assert.AreEqual(TutorialCardState.Active, view.Card.State);
                Assert.AreEqual("D", view.Card.Title);
                Assert.AreEqual("2 / 2", view.Card.Counter);
            }
        }

        [Test]
        public void ARunningHoldIsNotRestartedByAnIntermediateStep()
        {
            var view = new FakeView();
            var entries = Grouped();
            var sequence = SequenceOf(entries);
            using (var presenter = new TutorialCardPresenter(sequence, entries, view, "Done", "Ready", 0.5f))
            {
                sequence.Start();
                sequence.Raise(new TutorialSignal("a"));
                presenter.Tick(0.5f);
                Assert.AreEqual("B", view.Card.Title);
                sequence.Raise(new TutorialSignal("b"));
                Assert.AreEqual(TutorialCardState.Active, view.Card.State);
                Assert.AreEqual("C", view.Card.Title);
            }
        }

        [Test]
        public void TheEntriesStillMustMatchTheStepsOneToOne()
        {
            var entries = Grouped();
            var sequence = new TutorialSequence(TutorialStepMapper.ToSteps(entries.GetRange(0, 3)));
            Assert.Throws<System.ArgumentException>(() =>
                new TutorialCardPresenter(sequence, entries, new FakeView(), "Done", "Ready", 0.5f));
        }
    }
}

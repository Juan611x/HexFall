using System.Collections.Generic;
using HexFall.Tutorial;
using HexFall.Tutorial.Runtime;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // Binds a TutorialSequence to the HUD card: step cards, the done hold, the completion card and disposal.
    public class TutorialCardPresenterTests
    {
        private sealed class FakeView : ITutorialCardView
        {
            public TutorialCardModel Card;
            public bool Visible;
            public int HideCount;
            public int ShowCount;

            public void ShowCard(TutorialCardModel card)
            {
                Card = card;
                Visible = true;
                ShowCount++;
            }

            public void HideCard()
            {
                Visible = false;
                HideCount++;
            }
        }

        private static TutorialStepEntry Signal(string id, string signal, float amount = 1f) =>
            new TutorialStepEntry { id = id, title = id.ToUpperInvariant(), message = "m " + id, signalId = signal, requiredAmount = amount };

        // jump x2, a 1 s info step, then land.
        private static List<TutorialStepEntry> Entries() => new List<TutorialStepEntry>
        {
            Signal("jump", "jump", 2f),
            new TutorialStepEntry { id = "wait", title = "WAIT", message = "m wait", signalId = "", delaySeconds = 1f },
            Signal("land", "land"),
        };

        private static List<TutorialStepEntry> Threes() => new List<TutorialStepEntry>
        {
            Signal("a", "a"), Signal("b", "b"), Signal("c", "c"),
        };

        private static TutorialSequence SequenceOf(List<TutorialStepEntry> entries) =>
            new TutorialSequence(TutorialStepMapper.ToSteps(entries));

        private static TutorialCardPresenter Bind(TutorialSequence sequence, List<TutorialStepEntry> entries, FakeView view,
            string title = "Tutorial complete", string message = "Ready", float hold = 0.5f) =>
            new TutorialCardPresenter(sequence, entries, view, title, message, hold);

        private static void FinishThrees(TutorialSequence sequence)
        {
            sequence.Start();
            sequence.Raise(new TutorialSignal("a", 1f));
            sequence.Raise(new TutorialSignal("b", 1f));
            sequence.Raise(new TutorialSignal("c", 1f));
        }

        [Test]
        public void StartShowsTheFirstStepCard()
        {
            var view = new FakeView();
            var entries = Entries();
            var sequence = SequenceOf(entries);
            using (Bind(sequence, entries, view))
            {
                sequence.Start();
                Assert.IsTrue(view.Visible);
                Assert.AreEqual(TutorialCardState.Active, view.Card.State);
                Assert.AreEqual("JUMP", view.Card.Title);
                Assert.AreEqual("1 / 2", view.Card.Counter);
            }
        }

        [Test]
        public void CompletingAStepShowsItsDoneCardForTheHold()
        {
            var view = new FakeView();
            var entries = Threes();
            var sequence = SequenceOf(entries);
            using (var presenter = Bind(sequence, entries, view))
            {
                sequence.Start();
                sequence.Raise(new TutorialSignal("a", 1f));
                Assert.AreEqual(TutorialCardState.Done, view.Card.State);
                Assert.AreEqual("A", view.Card.Title);

                presenter.Tick(0.25f);
                Assert.AreEqual(TutorialCardState.Done, view.Card.State);

                presenter.Tick(0.25f);
                Assert.AreEqual(TutorialCardState.Active, view.Card.State);
                Assert.AreEqual("B", view.Card.Title);
                Assert.AreEqual("2 / 3", view.Card.Counter);
            }
        }

        [Test]
        public void AnInfoStepEndsWithoutADoneCard()
        {
            var view = new FakeView();
            var entries = Entries();
            var sequence = SequenceOf(entries);
            using (var presenter = Bind(sequence, entries, view))
            {
                sequence.Start();
                sequence.Raise(new TutorialSignal("jump", 2f));
                presenter.Tick(0.5f);
                Assert.AreEqual("Intro", view.Card.Counter);
                presenter.Tick(1f);
                Assert.AreEqual(TutorialCardState.Active, view.Card.State);
                Assert.AreEqual("LAND", view.Card.Title);
            }
        }

        [Test]
        public void AnInfoStepShowsItsTimerProgress()
        {
            var view = new FakeView();
            var entries = Entries();
            var sequence = SequenceOf(entries);
            using (var presenter = Bind(sequence, entries, view, hold: 0f))
            {
                sequence.Start();
                sequence.Raise(new TutorialSignal("jump", 2f));
                presenter.Tick(0.5f);
                Assert.IsTrue(view.Card.HasTimer);
                Assert.AreEqual(0.5f, view.Card.TimerFill01, 1e-4f);
            }
        }

        [Test]
        public void SignalProgressIsShownOnTheNextTick()
        {
            var view = new FakeView();
            var entries = new List<TutorialStepEntry>
            {
                new TutorialStepEntry { id = "move", title = "MOVE", message = "m", signalId = "move", requiredAmount = 10f, amountUnit = "m", amountLabel = "Distance" },
            };
            var sequence = SequenceOf(entries);
            using (var presenter = Bind(sequence, entries, view))
            {
                sequence.Start();
                sequence.Raise(new TutorialSignal("move", 5f));
                presenter.Tick(0f);
                Assert.AreEqual("5.0 / 10 m", view.Card.AmountText);
            }
        }

        [Test]
        public void ACompletionDuringTheHoldRestartsItWithTheNewestDoneCard()
        {
            var view = new FakeView();
            var entries = Threes();
            var sequence = SequenceOf(entries);
            using (var presenter = Bind(sequence, entries, view))
            {
                sequence.Start();
                sequence.Raise(new TutorialSignal("a", 1f));
                presenter.Tick(0.4f);
                sequence.Raise(new TutorialSignal("b", 1f));
                Assert.AreEqual("B", view.Card.Title);
                Assert.AreEqual(TutorialCardState.Done, view.Card.State);

                presenter.Tick(0.4f);
                Assert.AreEqual(TutorialCardState.Done, view.Card.State);
                Assert.AreEqual("B", view.Card.Title);

                presenter.Tick(0.2f);
                Assert.AreEqual(TutorialCardState.Active, view.Card.State);
                Assert.AreEqual("C", view.Card.Title);
            }
        }

        [Test]
        public void AZeroHoldSkipsTheDoneCard()
        {
            var view = new FakeView();
            var entries = Threes();
            var sequence = SequenceOf(entries);
            using (var presenter = Bind(sequence, entries, view, hold: 0f))
            {
                sequence.Start();
                sequence.Raise(new TutorialSignal("a", 1f));
                presenter.Tick(0f);
                Assert.AreEqual(TutorialCardState.Active, view.Card.State);
                Assert.AreEqual("B", view.Card.Title);
            }
        }

        [Test]
        public void FinishingShowsTheDoneCardThenTheCompleteCard()
        {
            var view = new FakeView();
            var entries = Threes();
            var sequence = SequenceOf(entries);
            using (var presenter = Bind(sequence, entries, view, "All done", "See you"))
            {
                FinishThrees(sequence);
                Assert.IsTrue(sequence.IsFinished);
                Assert.AreEqual(TutorialCardState.Done, view.Card.State);
                Assert.AreEqual("C", view.Card.Title);

                presenter.Tick(0.5f);
                Assert.AreEqual(TutorialCardState.Complete, view.Card.State);
                Assert.AreEqual("All done", view.Card.Title);
                Assert.AreEqual("See you", view.Card.Message);
                Assert.AreEqual("3 / 3", view.Card.Counter);

                presenter.Tick(5f);
                Assert.AreEqual(TutorialCardState.Complete, view.Card.State);
                Assert.IsTrue(view.Visible);
            }
        }

        [Test]
        public void AnEmptyCompletionTitleAndMessageHideTheCardAfterTheFinalHold()
        {
            var view = new FakeView();
            var entries = Threes();
            var sequence = SequenceOf(entries);
            using (var presenter = Bind(sequence, entries, view, "", ""))
            {
                FinishThrees(sequence);
                Assert.IsTrue(view.Visible);
                Assert.AreEqual(TutorialCardState.Done, view.Card.State);

                presenter.Tick(0.5f);
                Assert.IsFalse(view.Visible);
            }
        }

        [Test]
        public void AMessageAloneIsEnoughToShowTheCompleteCard()
        {
            var view = new FakeView();
            var entries = Threes();
            var sequence = SequenceOf(entries);
            using (var presenter = Bind(sequence, entries, view, "", "Go"))
            {
                FinishThrees(sequence);
                presenter.Tick(0.5f);
                Assert.IsTrue(view.Visible);
                Assert.AreEqual("Go", view.Card.Message);
            }
        }

        [Test]
        public void BindingToARunningSequenceShowsItsCurrentCardAtOnce()
        {
            var view = new FakeView();
            var entries = Entries();
            var sequence = SequenceOf(entries);
            sequence.Start();
            using (Bind(sequence, entries, view))
                Assert.AreEqual("JUMP", view.Card.Title);
        }

        [Test]
        public void DisposeHidesTheCardAndStopsListening()
        {
            var view = new FakeView();
            var entries = Threes();
            var sequence = SequenceOf(entries);
            var presenter = Bind(sequence, entries, view);
            sequence.Start();
            presenter.Dispose();
            var shown = view.ShowCount;

            sequence.Raise(new TutorialSignal("a", 1f));

            Assert.IsFalse(view.Visible);
            Assert.AreEqual(shown, view.ShowCount);
        }

        [Test]
        public void DisposeTwiceHidesOnce()
        {
            var view = new FakeView();
            var entries = Threes();
            var presenter = Bind(SequenceOf(entries), entries, view);
            presenter.Dispose();
            presenter.Dispose();
            Assert.AreEqual(1, view.HideCount);
        }

        [Test]
        public void TickAfterDisposeDoesNothing()
        {
            var view = new FakeView();
            var entries = Threes();
            var sequence = SequenceOf(entries);
            var presenter = Bind(sequence, entries, view);
            sequence.Start();
            presenter.Dispose();
            presenter.Tick(10f);
            Assert.IsTrue(sequence.IsRunning);
            Assert.IsFalse(view.Visible);
        }

        [Test]
        public void ConstructorRejectsBadArguments()
        {
            var entries = Threes();
            var sequence = SequenceOf(entries);
            Assert.Throws<System.ArgumentNullException>(() => Bind(null, entries, new FakeView()));
            Assert.Throws<System.ArgumentNullException>(() => Bind(sequence, null, new FakeView()));
            Assert.Throws<System.ArgumentNullException>(() => Bind(sequence, entries, null));
            Assert.Throws<System.ArgumentException>(() => Bind(sequence, entries.GetRange(0, 2), new FakeView()));
        }

        [Test]
        public void ADelayedCountedStepKeepsItsDoneCardForTheWholeWait()
        {
            var view = new FakeView();
            var entries = Threes();
            entries[0].endDelaySeconds = 2f;
            var sequence = SequenceOf(entries);
            using (var presenter = Bind(sequence, entries, view))
            {
                sequence.Start();
                sequence.Raise(new TutorialSignal("a", 1f));
                Assert.AreEqual(TutorialCardState.Done, view.Card.State);

                presenter.Tick(1f);
                presenter.Tick(0.9f);
                Assert.AreEqual(TutorialCardState.Done, view.Card.State);
                Assert.AreEqual("A", view.Card.Title);

                presenter.Tick(0.2f);
                Assert.AreEqual(TutorialCardState.Active, view.Card.State);
                Assert.AreEqual("B", view.Card.Title);
            }
        }

        [Test]
        public void ADelayedInfoStepKeepsItsCardDuringTheWait()
        {
            var view = new FakeView();
            var entries = Entries();
            entries[1].endDelaySeconds = 2f;
            var sequence = SequenceOf(entries);
            using (var presenter = Bind(sequence, entries, view))
            {
                sequence.Start();
                sequence.Raise(new TutorialSignal("jump", 2f));
                presenter.Tick(1f);
                Assert.IsTrue(sequence.IsWaiting);
                Assert.AreEqual("WAIT", view.Card.Title);

                presenter.Tick(1.5f);
                Assert.AreEqual("WAIT", view.Card.Title);

                presenter.Tick(0.5f);
                Assert.AreEqual("LAND", view.Card.Title);
            }
        }
    }
}

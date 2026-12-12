using System.Collections.Generic;
using HexFall.Tutorial;
using HexFall.Tutorial.Runtime;
using HexFall.UI;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // Binds a TutorialSequence to the HUD panel: message and progress on start, advance, tick and finish.
    public class TutorialPanelPresenterTests
    {
        private sealed class FakeView : ITutorialPanelView
        {
            public readonly List<string> Calls = new List<string>();
            public string Message;
            public float Progress;
            public bool Visible;
            public int HideCount;

            public void Show(string message, float progress01)
            {
                Message = message;
                Progress = progress01;
                Visible = true;
                Calls.Add("show:" + message);
            }

            public void Hide()
            {
                Visible = false;
                HideCount++;
                Calls.Add("hide");
            }
        }

        private static TutorialSequence TwoSteps(float delaySeconds = 2f) => new TutorialSequence(new[]
        {
            new TutorialStep("jump", "Press Space to jump", new SignalCondition("jump", 2f)),
            new TutorialStep("wait", "Wait a moment", new DelayCondition(delaySeconds)),
        });

        [Test]
        public void StartShowsTheFirstStepWithZeroProgress()
        {
            var view = new FakeView();
            var sequence = TwoSteps();
            using (new TutorialPanelPresenter(sequence, view, "Done"))
            {
                sequence.Start();
                Assert.AreEqual("Press Space to jump", view.Message);
                Assert.AreEqual(0f, view.Progress);
                Assert.IsTrue(view.Visible);
            }
        }

        [Test]
        public void AdvancingShowsTheNextStep()
        {
            var view = new FakeView();
            var sequence = TwoSteps();
            using (new TutorialPanelPresenter(sequence, view, "Done"))
            {
                sequence.Start();
                sequence.Raise(new TutorialSignal("jump", 2f));
                Assert.AreEqual("Wait a moment", view.Message);
                Assert.AreEqual(0f, view.Progress);
            }
        }

        [Test]
        public void SignalProgressIsShownOnTheNextRefresh()
        {
            var view = new FakeView();
            var sequence = TwoSteps();
            using (var presenter = new TutorialPanelPresenter(sequence, view, "Done"))
            {
                sequence.Start();
                sequence.Raise(new TutorialSignal("jump", 1f));
                presenter.Tick(0f);
                Assert.AreEqual(0.5f, view.Progress, 1e-4f);
            }
        }

        [Test]
        public void TickAdvancesTheSequenceAndShowsTheProgress()
        {
            var view = new FakeView();
            var sequence = TwoSteps(2f);
            using (var presenter = new TutorialPanelPresenter(sequence, view, "Done"))
            {
                sequence.Start();
                sequence.Raise(new TutorialSignal("jump", 2f));
                presenter.Tick(1f);
                Assert.AreEqual("Wait a moment", view.Message);
                Assert.AreEqual(0.5f, view.Progress, 1e-4f);
            }
        }

        [Test]
        public void FinishingShowsTheCompletionMessageWithFullProgress()
        {
            var view = new FakeView();
            var sequence = TwoSteps(1f);
            using (var presenter = new TutorialPanelPresenter(sequence, view, "Well done"))
            {
                sequence.Start();
                sequence.Raise(new TutorialSignal("jump", 2f));
                presenter.Tick(1f);
                Assert.IsTrue(sequence.IsFinished);
                Assert.AreEqual("Well done", view.Message);
                Assert.AreEqual(1f, view.Progress);
                Assert.IsTrue(view.Visible);
            }
        }

        [Test]
        public void TickAfterFinishKeepsTheCompletionMessage()
        {
            var view = new FakeView();
            var sequence = TwoSteps(1f);
            using (var presenter = new TutorialPanelPresenter(sequence, view, "Well done"))
            {
                sequence.Start();
                sequence.Raise(new TutorialSignal("jump", 2f));
                presenter.Tick(1f);
                presenter.Tick(1f);
                Assert.AreEqual("Well done", view.Message);
            }
        }

        [Test]
        public void AnEmptyCompletionMessageHidesThePanelOnFinish()
        {
            var view = new FakeView();
            var sequence = TwoSteps(1f);
            using (var presenter = new TutorialPanelPresenter(sequence, view, ""))
            {
                sequence.Start();
                sequence.Raise(new TutorialSignal("jump", 2f));
                presenter.Tick(1f);
                Assert.IsFalse(view.Visible);
            }
        }

        [Test]
        public void DisposeHidesThePanelAndStopsListening()
        {
            var view = new FakeView();
            var sequence = TwoSteps();
            var presenter = new TutorialPanelPresenter(sequence, view, "Done");
            sequence.Start();
            presenter.Dispose();
            var calls = view.Calls.Count;

            sequence.Raise(new TutorialSignal("jump", 2f));

            Assert.IsFalse(view.Visible);
            Assert.AreEqual(calls, view.Calls.Count);
        }

        [Test]
        public void DisposeTwiceHidesOnce()
        {
            var view = new FakeView();
            var presenter = new TutorialPanelPresenter(TwoSteps(), view, "Done");
            presenter.Dispose();
            presenter.Dispose();
            Assert.AreEqual(1, view.HideCount);
        }

        [Test]
        public void TickAfterDisposeDoesNothing()
        {
            var view = new FakeView();
            var sequence = TwoSteps(1f);
            var presenter = new TutorialPanelPresenter(sequence, view, "Done");
            sequence.Start();
            presenter.Dispose();
            presenter.Tick(10f);
            Assert.IsTrue(sequence.IsRunning);
            Assert.IsFalse(view.Visible);
        }

        [Test]
        public void BindingToARunningSequenceShowsItsCurrentStepAtOnce()
        {
            var view = new FakeView();
            var sequence = TwoSteps();
            sequence.Start();
            using (new TutorialPanelPresenter(sequence, view, "Done"))
                Assert.AreEqual("Press Space to jump", view.Message);
        }

        [Test]
        public void ConstructorRejectsNullArguments()
        {
            Assert.Throws<System.ArgumentNullException>(() => new TutorialPanelPresenter(null, new FakeView(), "x"));
            Assert.Throws<System.ArgumentNullException>(() => new TutorialPanelPresenter(TwoSteps(), null, "x"));
        }
    }

    public class TutorialStepMapperTests
    {
        private static TutorialStepEntry Signal(string id, string message, string signal, float amount = 1f) =>
            new TutorialStepEntry { id = id, message = message, signalId = signal, requiredAmount = amount };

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
    }
}

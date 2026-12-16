using System;
using System.Collections.Generic;
using HexFall.Tutorial;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class TutorialSequenceTests
    {
        private static TutorialStep Signal(string id, string signal, float required = 1f) =>
            new TutorialStep(id, id, new SignalCondition(signal, required));

        private static TutorialStep Delay(string id, float seconds) =>
            new TutorialStep(id, id, new DelayCondition(seconds));

        private static List<string> Record(TutorialSequence sequence)
        {
            var log = new List<string>();
            sequence.StepStarted += step => log.Add("start:" + step.Id);
            sequence.StepCompleted += step => log.Add("done:" + step.Id);
            sequence.Finished += () => log.Add("finished");
            return log;
        }

        [Test]
        public void Start_BeginsFirstStep()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x"), Signal("b", "y") });
            var log = Record(sequence);

            sequence.Start();

            Assert.IsTrue(sequence.IsRunning);
            Assert.IsFalse(sequence.IsFinished);
            Assert.AreEqual(0, sequence.CurrentIndex);
            Assert.AreEqual("a", sequence.Current.Id);
            CollectionAssert.AreEqual(new[] { "start:a" }, log);
        }

        [Test]
        public void BeforeStart_NothingIsCurrentAndSignalsAreIgnored()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x") });
            var log = Record(sequence);

            sequence.Raise(new TutorialSignal("x"));
            sequence.Tick(1f);
            sequence.Start();

            Assert.AreEqual("a", sequence.Current.Id);
            CollectionAssert.AreEqual(new[] { "start:a" }, log);
        }

        [Test]
        public void MatchingSignal_AdvancesToNextStep()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x"), Signal("b", "y") });
            var log = Record(sequence);
            sequence.Start();

            sequence.Raise(new TutorialSignal("x"));

            Assert.AreEqual("b", sequence.Current.Id);
            Assert.AreEqual(1, sequence.CurrentIndex);
            CollectionAssert.AreEqual(new[] { "start:a", "done:a", "start:b" }, log);
        }

        [Test]
        public void NonMatchingSignal_DoesNotAdvance()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x"), Signal("b", "y") });
            sequence.Start();

            sequence.Raise(new TutorialSignal("z"));

            Assert.AreEqual("a", sequence.Current.Id);
        }

        [Test]
        public void SignalForLaterStep_IsIgnoredUntilThatStepIsCurrent()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x"), Signal("b", "y") });
            sequence.Start();

            sequence.Raise(new TutorialSignal("y"));
            Assert.AreEqual("a", sequence.Current.Id);

            sequence.Raise(new TutorialSignal("x"));
            Assert.AreEqual("b", sequence.Current.Id);
        }

        [Test]
        public void Signal_IsNotCarriedIntoTheNextStep()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x"), Signal("b", "x") });
            sequence.Start();

            sequence.Raise(new TutorialSignal("x"));

            Assert.AreEqual("b", sequence.Current.Id);
        }

        [Test]
        public void AccumulatedAmounts_CompleteTheStep()
        {
            var sequence = new TutorialSequence(new[] { Signal("move", "moved", 3f) });
            sequence.Start();

            sequence.Raise(new TutorialSignal("moved", 1.2f));
            sequence.Raise(new TutorialSignal("moved", 1.2f));
            Assert.IsTrue(sequence.IsRunning);
            Assert.AreEqual(0.8f, sequence.Current.Condition.Progress, 1e-5f);

            sequence.Raise(new TutorialSignal("moved", 0.6f));
            Assert.IsTrue(sequence.IsFinished);
        }

        [Test]
        public void DelayStep_AdvancesOnTick()
        {
            var sequence = new TutorialSequence(new[] { Delay("read", 2f), Signal("b", "y") });
            sequence.Start();

            sequence.Tick(1f);
            Assert.AreEqual("read", sequence.Current.Id);

            sequence.Tick(1f);
            Assert.AreEqual("b", sequence.Current.Id);
        }

        [Test]
        public void Tick_OnlyReachesTheCurrentStep()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x"), Delay("later", 1f) });
            sequence.Start();

            sequence.Tick(5f);
            sequence.Raise(new TutorialSignal("x"));
            Assert.AreEqual("later", sequence.Current.Id);

            sequence.Tick(0.5f);
            Assert.AreEqual("later", sequence.Current.Id);
        }

        [Test]
        public void LastStep_RaisesCompletedThenFinishedOnce()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x") });
            var log = Record(sequence);
            sequence.Start();

            sequence.Raise(new TutorialSignal("x"));
            sequence.Raise(new TutorialSignal("x"));
            sequence.Tick(1f);

            Assert.IsTrue(sequence.IsFinished);
            Assert.IsFalse(sequence.IsRunning);
            Assert.IsNull(sequence.Current);
            CollectionAssert.AreEqual(new[] { "start:a", "done:a", "finished" }, log);
        }

        [Test]
        public void ZeroDelayNextStep_CompletesImmediately()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x"), Delay("quick", 0f), Signal("c", "z") });
            var log = Record(sequence);
            sequence.Start();

            sequence.Raise(new TutorialSignal("x"));

            Assert.AreEqual("c", sequence.Current.Id);
            CollectionAssert.AreEqual(
                new[] { "start:a", "done:a", "start:quick", "done:quick", "start:c" }, log);
        }

        [Test]
        public void ZeroDelayLastStep_FinishesOnStart()
        {
            var sequence = new TutorialSequence(new[] { Delay("quick", 0f) });
            var log = Record(sequence);

            sequence.Start();

            Assert.IsTrue(sequence.IsFinished);
            CollectionAssert.AreEqual(new[] { "start:quick", "done:quick", "finished" }, log);
        }

        [Test]
        public void Start_WhileRunning_IsNoOp()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x"), Signal("b", "y") });
            var log = Record(sequence);
            sequence.Start();
            sequence.Raise(new TutorialSignal("x"));

            sequence.Start();

            Assert.AreEqual("b", sequence.Current.Id);
            CollectionAssert.AreEqual(new[] { "start:a", "done:a", "start:b" }, log);
        }

        [Test]
        public void Start_ResetsConditionsLeftOverFromEarlierRun()
        {
            var condition = new SignalCondition("x");
            condition.OnSignal(new TutorialSignal("x"));
            var sequence = new TutorialSequence(new[] { new TutorialStep("a", "a", condition) });

            sequence.Start();

            Assert.IsTrue(sequence.IsRunning);
        }

        [Test]
        public void Start_AfterFinish_RunsAgain()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x") });
            sequence.Start();
            sequence.Raise(new TutorialSignal("x"));

            sequence.Start();

            Assert.IsTrue(sequence.IsRunning);
            Assert.AreEqual("a", sequence.Current.Id);
        }

        [Test]
        public void TutorialSequence_WorksThroughTheSinkInterface()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x") });
            ITutorialSignalSink sink = sequence;
            sequence.Start();

            sink.Raise(new TutorialSignal("x"));

            Assert.IsTrue(sequence.IsFinished);
        }

        [Test]
        public void Constructors_ValidateArguments()
        {
            var condition = new SignalCondition("x");

            Assert.Throws<ArgumentNullException>(() => new TutorialSequence(null));
            Assert.Throws<ArgumentException>(() => new TutorialSequence(new TutorialStep[0]));
            Assert.Throws<ArgumentException>(() => new TutorialSequence(new TutorialStep[] { null }));
            Assert.Throws<ArgumentException>(() => new TutorialStep("", "m", condition));
            Assert.Throws<ArgumentNullException>(() => new TutorialStep("a", null, condition));
            Assert.Throws<ArgumentNullException>(() => new TutorialStep("a", "m", null));
        }

        [Test]
        public void CompletedHandler_RaisingNextStepSignal_CompletesBothStepsOnceInOrder()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x"), Signal("b", "y"), Signal("c", "z") });
            var log = Record(sequence);
            sequence.StepCompleted += step =>
            {
                if (step.Id == "a") sequence.Raise(new TutorialSignal("y"));
            };
            sequence.Start();

            sequence.Raise(new TutorialSignal("x"));

            Assert.AreEqual("c", sequence.Current.Id);
            CollectionAssert.AreEqual(new[] { "start:a", "done:a", "start:b", "done:b", "start:c" }, log);
        }

        [Test]
        public void CompletedHandler_RaisingSameSignalAgain_DoesNotCompleteTheStepTwiceOrSkip()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x"), Signal("b", "y"), Signal("c", "z") });
            var log = Record(sequence);
            sequence.StepCompleted += step =>
            {
                if (step.Id == "a") sequence.Raise(new TutorialSignal("x"));
            };
            sequence.Start();

            sequence.Raise(new TutorialSignal("x"));

            Assert.AreEqual("b", sequence.Current.Id);
            CollectionAssert.AreEqual(new[] { "start:a", "done:a", "start:b" }, log);
        }

        [Test]
        public void CompletedHandler_RaisingSignalForTheStepAfterNext_DoesNotSkipTheNextStep()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x"), Signal("b", "y"), Signal("c", "z") });
            var log = Record(sequence);
            sequence.StepCompleted += step =>
            {
                if (step.Id == "a") sequence.Raise(new TutorialSignal("z"));
            };
            sequence.Start();

            sequence.Raise(new TutorialSignal("x"));

            Assert.AreEqual("b", sequence.Current.Id);
            CollectionAssert.AreEqual(new[] { "start:a", "done:a", "start:b" }, log);
        }

        [Test]
        public void CompletedHandler_RaisingDuringLastStep_FinishesExactlyOnce()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x"), Signal("b", "y") });
            var log = Record(sequence);
            sequence.StepCompleted += step =>
            {
                if (step.Id == "b")
                {
                    sequence.Raise(new TutorialSignal("y"));
                    sequence.Tick(1f);
                }
            };
            sequence.Start();
            sequence.Raise(new TutorialSignal("x"));

            sequence.Raise(new TutorialSignal("y"));

            Assert.IsTrue(sequence.IsFinished);
            CollectionAssert.AreEqual(
                new[] { "start:a", "done:a", "start:b", "done:b", "finished" }, log);
        }

        [Test]
        public void StartedHandler_TickingADelayStep_IsDeferredUntilTheHandlerReturns()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x"), Delay("d", 1f), Signal("c", "z") });
            var log = Record(sequence);
            sequence.StepStarted += step =>
            {
                if (step.Id != "d") return;
                sequence.Tick(1f);
                log.Add("handler-end");
            };
            sequence.Start();

            sequence.Raise(new TutorialSignal("x"));

            Assert.AreEqual("c", sequence.Current.Id);
            CollectionAssert.AreEqual(
                new[] { "start:a", "done:a", "start:d", "handler-end", "done:d", "start:c" }, log);
        }

        [Test]
        public void NestedRaiseAndTick_AreProcessedInFifoOrder()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x"), Delay("d", 1f), Signal("c", "z") });
            var log = Record(sequence);
            sequence.StepCompleted += step =>
            {
                if (step.Id != "a") return;
                sequence.Raise(new TutorialSignal("z"));
                sequence.Tick(1f);
                sequence.Raise(new TutorialSignal("z"));
            };
            sequence.Start();

            sequence.Raise(new TutorialSignal("x"));

            Assert.IsTrue(sequence.IsFinished);
            CollectionAssert.AreEqual(
                new[] { "start:a", "done:a", "start:d", "done:d", "start:c", "done:c", "finished" }, log);
        }

        [Test]
        public void StartedHandler_CallingStart_IsNoOp()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x") });
            var log = Record(sequence);
            sequence.StepStarted += _ => sequence.Start();

            sequence.Start();

            Assert.AreEqual("a", sequence.Current.Id);
            CollectionAssert.AreEqual(new[] { "start:a" }, log);
        }

        [Test]
        public void FinishedHandler_CallingStart_RestartsAfterTheDispatch()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x"), Signal("b", "y") });
            var log = Record(sequence);
            var restarted = false;
            sequence.Finished += () =>
            {
                if (restarted) return;
                restarted = true;
                sequence.Start();
            };
            sequence.Start();
            sequence.Raise(new TutorialSignal("x"));

            sequence.Raise(new TutorialSignal("y"));

            Assert.IsTrue(sequence.IsRunning);
            Assert.AreEqual(0, sequence.CurrentIndex);
            CollectionAssert.AreEqual(
                new[] { "start:a", "done:a", "start:b", "done:b", "finished", "start:a" }, log);
        }

        [Test]
        public void FinishedHandler_CallingStartSeveralTimes_RestartsOnce()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x") });
            var log = Record(sequence);
            var restarted = false;
            sequence.Finished += () =>
            {
                if (restarted) return;
                restarted = true;
                sequence.Start();
                sequence.Start();
                sequence.Start();
            };
            sequence.Start();

            sequence.Raise(new TutorialSignal("x"));

            CollectionAssert.AreEqual(new[] { "start:a", "done:a", "finished", "start:a" }, log);
            Assert.IsTrue(sequence.IsRunning);
        }

        [Test]
        public void FinishedHandler_CallingStartThenThrowing_DiscardsTheRestart()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x") });
            var log = Record(sequence);
            sequence.Finished += () =>
            {
                sequence.Start();
                throw new InvalidOperationException("boom");
            };
            sequence.Start();

            Assert.Throws<InvalidOperationException>(() => sequence.Raise(new TutorialSignal("x")));

            Assert.IsTrue(sequence.IsFinished);
            Assert.IsFalse(sequence.IsRunning);
            CollectionAssert.AreEqual(new[] { "start:a", "done:a", "finished" }, log);
        }

        [Test]
        public void HandlerException_DoesNotLeaveTheSequenceStuck()
        {
            var sequence = new TutorialSequence(new[] { Signal("a", "x"), Signal("b", "y"), Signal("c", "z") });
            var shouldThrow = true;
            sequence.StepCompleted += step =>
            {
                if (shouldThrow && step.Id == "a")
                {
                    sequence.Raise(new TutorialSignal("y"));
                    throw new InvalidOperationException("boom");
                }
            };
            sequence.Start();
            Assert.Throws<InvalidOperationException>(() => sequence.Raise(new TutorialSignal("x")));
            shouldThrow = false;

            sequence.Raise(new TutorialSignal("x"));
            sequence.Raise(new TutorialSignal("y"));

            Assert.AreEqual("c", sequence.Current.Id);
        }

        [Test]
        public void Sequence_CopiesTheStepList()
        {
            var steps = new List<TutorialStep> { Signal("a", "x"), Signal("b", "y") };
            var sequence = new TutorialSequence(steps);

            steps.Clear();
            sequence.Start();

            Assert.AreEqual("a", sequence.Current.Id);
        }

        [Test]
        public void StepCountAndStepAt_ExposeTheStepsInOrder()
        {
            var a = Signal("a", "x");
            var b = Signal("b", "y");
            var sequence = new TutorialSequence(new[] { a, b });

            Assert.AreEqual(2, sequence.StepCount);
            Assert.AreSame(a, sequence.StepAt(0));
            Assert.AreSame(b, sequence.StepAt(1));
            Assert.Throws<ArgumentOutOfRangeException>(() => sequence.StepAt(2));
            Assert.Throws<ArgumentOutOfRangeException>(() => sequence.StepAt(-1));
        }

        private static TutorialStep Delayed(string id, string signal, float endDelay) =>
            new TutorialStep(id, id, new SignalCondition(signal, 1f), null, endDelay);

        [Test]
        public void EndDelay_HoldsTheNextStepUntilItElapsesAcrossTicks()
        {
            var sequence = new TutorialSequence(new[] { Delayed("a", "x", 2f), Signal("b", "y") });
            var log = Record(sequence);
            sequence.Start();

            sequence.Raise(new TutorialSignal("x"));
            CollectionAssert.AreEqual(new[] { "start:a", "done:a" }, log);
            Assert.IsTrue(sequence.IsWaiting);
            Assert.IsTrue(sequence.IsRunning);
            Assert.AreEqual("a", sequence.Current.Id);
            Assert.AreEqual(0, sequence.CurrentIndex);

            sequence.Tick(0.9f);
            sequence.Tick(0.9f);
            CollectionAssert.AreEqual(new[] { "start:a", "done:a" }, log);
            Assert.IsTrue(sequence.IsWaiting);

            sequence.Tick(0.3f);
            CollectionAssert.AreEqual(new[] { "start:a", "done:a", "start:b" }, log);
            Assert.IsFalse(sequence.IsWaiting);
            Assert.AreEqual("b", sequence.Current.Id);
        }

        [Test]
        public void EndDelay_IgnoresSignalsDuringTheWait()
        {
            var sequence = new TutorialSequence(new[] { Delayed("a", "x", 1f), Signal("b", "y") });
            var log = Record(sequence);
            sequence.Start();
            sequence.Raise(new TutorialSignal("x"));

            sequence.Raise(new TutorialSignal("y"));
            sequence.Raise(new TutorialSignal("x"));
            Assert.IsTrue(sequence.IsWaiting);

            sequence.Tick(1f);
            Assert.IsFalse(sequence.IsWaiting);
            Assert.AreEqual("b", sequence.Current.Id);
            CollectionAssert.AreEqual(new[] { "start:a", "done:a", "start:b" }, log);
        }

        [Test]
        public void ZeroEndDelay_AdvancesImmediately()
        {
            var sequence = new TutorialSequence(new[] { Delayed("a", "x", 0f), Signal("b", "y") });
            var log = Record(sequence);
            sequence.Start();
            sequence.Raise(new TutorialSignal("x"));

            Assert.IsFalse(sequence.IsWaiting);
            CollectionAssert.AreEqual(new[] { "start:a", "done:a", "start:b" }, log);
        }

        [Test]
        public void EndDelay_OnTheLastStepFinishesOnlyAfterTheDelay()
        {
            var sequence = new TutorialSequence(new[] { Delayed("a", "x", 1.5f) });
            var log = Record(sequence);
            sequence.Start();
            sequence.Raise(new TutorialSignal("x"));

            Assert.IsTrue(sequence.IsWaiting);
            Assert.IsTrue(sequence.IsRunning);
            Assert.IsFalse(sequence.IsFinished);
            sequence.Tick(1f);
            Assert.IsFalse(sequence.IsFinished);

            sequence.Tick(0.5f);
            Assert.IsTrue(sequence.IsFinished);
            Assert.IsFalse(sequence.IsWaiting);
            CollectionAssert.AreEqual(new[] { "start:a", "done:a", "finished" }, log);
        }

        [Test]
        public void EndDelay_NeverCompletesAStepTwice()
        {
            var sequence = new TutorialSequence(new[] { Delayed("a", "x", 1f), Signal("b", "y") });
            var log = Record(sequence);
            sequence.Start();
            sequence.Raise(new TutorialSignal("x"));
            sequence.Tick(0.4f);
            sequence.Raise(new TutorialSignal("x"));
            sequence.Tick(0.6f);

            CollectionAssert.AreEqual(new[] { "start:a", "done:a", "start:b" }, log);
        }

        [Test]
        public void EndDelay_ChainsThroughAnAlreadyMetNextStep()
        {
            var sequence = new TutorialSequence(new[] { Delayed("a", "x", 1f), Delay("b", 0f), Signal("c", "z") });
            var log = Record(sequence);
            sequence.Start();
            sequence.Raise(new TutorialSignal("x"));
            sequence.Tick(1f);

            CollectionAssert.AreEqual(new[] { "start:a", "done:a", "start:b", "done:b", "start:c" }, log);
        }

        [Test]
        public void InvalidEndDelays_ClampToZero()
        {
            foreach (var bad in new[] { -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                var step = Delayed("a", "x", bad);
                Assert.AreEqual(0f, step.EndDelaySeconds);
            }

            Assert.AreEqual(2.5f, Delayed("a", "x", 2.5f).EndDelaySeconds);
            Assert.AreEqual(0f, Signal("a", "x").EndDelaySeconds);
        }

        [Test]
        public void Start_AfterFinishingWithADelayClearsTheWait()
        {
            var sequence = new TutorialSequence(new[] { Delayed("a", "x", 1f) });
            sequence.Start();
            sequence.Raise(new TutorialSignal("x"));
            sequence.Tick(1f);
            Assert.IsTrue(sequence.IsFinished);

            sequence.Start();
            Assert.IsFalse(sequence.IsWaiting);
            Assert.IsTrue(sequence.IsRunning);
            Assert.AreEqual(0, sequence.CurrentIndex);
        }

        [Test]
        public void Start_WhileWaitingIsIgnoredAndTheWaitContinues()
        {
            var sequence = new TutorialSequence(new[] { Delayed("a", "x", 1f), Signal("b", "y") });
            var log = Record(sequence);
            sequence.Start();
            sequence.Raise(new TutorialSignal("x"));
            sequence.Start();

            Assert.IsTrue(sequence.IsWaiting);
            sequence.Tick(1f);
            CollectionAssert.AreEqual(new[] { "start:a", "done:a", "start:b" }, log);
        }
    }
}

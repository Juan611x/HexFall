using System;
using System.Collections.Generic;
using HexFall.Tutorial;
using HexFall.Tutorial.Runtime;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // Runs the enter actions of each step that starts, by verb, and never lets a bad action break the sequence.
    public class TutorialActionDispatcherTests
    {
        private readonly List<string> _calls = new List<string>();
        private readonly List<string> _warnings = new List<string>();

        [SetUp]
        public void SetUp()
        {
            _calls.Clear();
            _warnings.Clear();
        }

        private static TutorialStep Step(string id, string signal, params string[] actions) =>
            new TutorialStep(id, id, new SignalCondition(new[] { signal }, 1f), actions);

        private TutorialActionDispatcher Dispatcher(TutorialSequence sequence)
        {
            var dispatcher = new TutorialActionDispatcher(sequence, _warnings.Add);
            dispatcher.Register("show", arg => _calls.Add("show:" + arg));
            dispatcher.Register("hide", arg => _calls.Add("hide:" + arg));
            dispatcher.Register("drain_shield", arg => _calls.Add("drain[" + arg + "]"));
            return dispatcher;
        }

        [Test]
        public void TheFirstStepsActionsRunOnStartInOrder()
        {
            var sequence = new TutorialSequence(new[] { Step("a", "x", "hide:old", "show:new") });
            using (Dispatcher(sequence))
            {
                sequence.Start();
                CollectionAssert.AreEqual(new[] { "hide:old", "show:new" }, _calls);
            }
        }

        [Test]
        public void ALaterStepsActionsRunWhenItStarts()
        {
            var sequence = new TutorialSequence(new[] { Step("a", "x"), Step("b", "y", "show:b") });
            using (Dispatcher(sequence))
            {
                sequence.Start();
                Assert.IsEmpty(_calls);
                sequence.Raise(new TutorialSignal("x"));
                CollectionAssert.AreEqual(new[] { "show:b" }, _calls);
            }
        }

        [Test]
        public void AnActionWithoutAnArgumentReachesItsHandlerWithAnEmptyOne()
        {
            var sequence = new TutorialSequence(new[] { Step("a", "x", "drain_shield") });
            using (Dispatcher(sequence))
            {
                sequence.Start();
                CollectionAssert.AreEqual(new[] { "drain[]" }, _calls);
            }
        }

        [Test]
        public void VerbAndArgumentAreSplitAtTheFirstColonAndTrimmed()
        {
            var seen = new List<string>();
            var sequence = new TutorialSequence(new[] { Step("a", "x", "  damage_player : 30:5 ") });
            using (var dispatcher = new TutorialActionDispatcher(sequence, _warnings.Add))
            {
                dispatcher.Register("damage_player", arg => seen.Add(arg));
                sequence.Start();
            }

            CollectionAssert.AreEqual(new[] { "30:5" }, seen);
        }

        [Test]
        public void AnUnknownVerbWarnsAndTheRestStillRun()
        {
            var sequence = new TutorialSequence(new[] { Step("a", "x", "explode:now", "show:ok") });
            using (Dispatcher(sequence))
            {
                Assert.DoesNotThrow(() => sequence.Start());
                CollectionAssert.AreEqual(new[] { "show:ok" }, _calls);
                Assert.AreEqual(1, _warnings.Count);
                StringAssert.Contains("explode", _warnings[0]);
            }
        }

        [Test]
        public void AHandlerThatThrowsWarnsAndTheRestStillRun()
        {
            var sequence = new TutorialSequence(new[] { Step("a", "x", "boom:1", "show:ok") });
            using (var dispatcher = new TutorialActionDispatcher(sequence, _warnings.Add))
            {
                dispatcher.Register("boom", arg => throw new InvalidOperationException("bad"));
                dispatcher.Register("show", arg => _calls.Add("show:" + arg));
                Assert.DoesNotThrow(() => sequence.Start());
            }

            CollectionAssert.AreEqual(new[] { "show:ok" }, _calls);
            Assert.AreEqual(1, _warnings.Count);
            StringAssert.Contains("boom", _warnings[0]);
        }

        [Test]
        public void ARestartRunsTheFirstStepsActionsAgain()
        {
            var sequence = new TutorialSequence(new[] { Step("a", "x", "show:a") });
            using (Dispatcher(sequence))
            {
                sequence.Start();
                sequence.Raise(new TutorialSignal("x"));
                sequence.Start();
                CollectionAssert.AreEqual(new[] { "show:a", "show:a" }, _calls);
            }
        }

        [Test]
        public void ADisposedDispatcherRunsNothing()
        {
            var sequence = new TutorialSequence(new[] { Step("a", "x", "show:a") });
            Dispatcher(sequence).Dispose();
            sequence.Start();
            Assert.IsEmpty(_calls);
        }

        [Test]
        public void TheLastHandlerRegisteredForAVerbWins()
        {
            var sequence = new TutorialSequence(new[] { Step("a", "x", "show:a") });
            using (var dispatcher = Dispatcher(sequence))
            {
                dispatcher.Register("show", arg => _calls.Add("replaced:" + arg));
                sequence.Start();
            }

            CollectionAssert.AreEqual(new[] { "replaced:a" }, _calls);
        }

        [Test]
        public void BadArgumentsAreRejected()
        {
            var sequence = new TutorialSequence(new[] { Step("a", "x") });
            Assert.Throws<ArgumentNullException>(() => new TutorialActionDispatcher(null, _warnings.Add));
            Assert.Throws<ArgumentNullException>(() => new TutorialActionDispatcher(sequence, null));
            using (var dispatcher = new TutorialActionDispatcher(sequence, _warnings.Add))
            {
                Assert.Throws<ArgumentException>(() => dispatcher.Register(" ", arg => { }));
                Assert.Throws<ArgumentNullException>(() => dispatcher.Register("show", null));
            }
        }
    }
}

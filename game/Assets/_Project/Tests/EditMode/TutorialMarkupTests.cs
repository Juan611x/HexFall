using System.Collections.Generic;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class TutorialMarkupTests
    {
        private static void AssertText(TutorialMarkupRun run, TutorialMarkupKind kind, string text)
        {
            Assert.AreEqual(kind, run.Kind);
            Assert.AreEqual(text, run.Text);
        }

        [Test]
        public void NullAndEmptyParseToNoRuns()
        {
            Assert.AreEqual(0, TutorialMarkup.Parse(null).Count);
            Assert.AreEqual(0, TutorialMarkup.Parse("").Count);
        }

        [Test]
        public void PlainTextIsOneRun()
        {
            var runs = TutorialMarkup.Parse("Walk around");
            Assert.AreEqual(1, runs.Count);
            AssertText(runs[0], TutorialMarkupKind.Text, "Walk around");
        }

        [Test]
        public void AKeyCapBecomesAKeyRunBetweenText()
        {
            var runs = TutorialMarkup.Parse("Press [C] to crouch");
            Assert.AreEqual(3, runs.Count);
            AssertText(runs[0], TutorialMarkupKind.Text, "Press ");
            AssertText(runs[1], TutorialMarkupKind.Key, "C");
            AssertText(runs[2], TutorialMarkupKind.Text, " to crouch");
        }

        [Test]
        public void AKeyLabelMayBeAWord()
        {
            var runs = TutorialMarkup.Parse("[Space]");
            Assert.AreEqual(1, runs.Count);
            AssertText(runs[0], TutorialMarkupKind.Key, "Space");
        }

        [Test]
        public void MouseTokensCarryTheButtonAndHold()
        {
            var runs = TutorialMarkup.Parse("{LMB}{LMB-hold}{RMB}");
            Assert.AreEqual(3, runs.Count);
            Assert.AreEqual(TutorialMarkupKind.Mouse, runs[0].Kind);
            Assert.AreEqual(TutorialMouseButton.Left, runs[0].Button);
            Assert.IsFalse(runs[0].Hold);
            Assert.AreEqual(TutorialMouseButton.Left, runs[1].Button);
            Assert.IsTrue(runs[1].Hold);
            Assert.AreEqual(TutorialMouseButton.Right, runs[2].Button);
            Assert.IsFalse(runs[2].Hold);
        }

        [Test]
        public void StarsMakeABoldRun()
        {
            var runs = TutorialMarkup.Parse("Use *W A S D* to move");
            Assert.AreEqual(3, runs.Count);
            AssertText(runs[0], TutorialMarkupKind.Text, "Use ");
            AssertText(runs[1], TutorialMarkupKind.Bold, "W A S D");
            AssertText(runs[2], TutorialMarkupKind.Text, " to move");
        }

        [Test]
        public void UnknownBracesStayLiteral()
        {
            var runs = TutorialMarkup.Parse("a {FOO} b");
            Assert.AreEqual(1, runs.Count);
            AssertText(runs[0], TutorialMarkupKind.Text, "a {FOO} b");
        }

        [TestCase("open [C")]
        [TestCase("open {LMB")]
        [TestCase("open *bold")]
        [TestCase("empty [] key")]
        [TestCase("empty ** bold")]
        public void UnclosedOrEmptyTokensStayLiteral(string markup)
        {
            var runs = TutorialMarkup.Parse(markup);
            Assert.AreEqual(1, runs.Count);
            AssertText(runs[0], TutorialMarkupKind.Text, markup);
        }

        [Test]
        public void AStrayOpenBracketDoesNotSwallowALaterToken()
        {
            var runs = TutorialMarkup.Parse("a [ b [E]");
            Assert.AreEqual(2, runs.Count);
            AssertText(runs[0], TutorialMarkupKind.Text, "a [ b ");
            AssertText(runs[1], TutorialMarkupKind.Key, "E");
        }

        [Test]
        public void ARealisticMessageParsesInOrder()
        {
            var runs = TutorialMarkup.Parse("Pick up the orb with [E], then hold {LMB-hold} to cast.");
            var kinds = new List<TutorialMarkupKind>();
            foreach (var run in runs) kinds.Add(run.Kind);
            CollectionAssert.AreEqual(new[]
            {
                TutorialMarkupKind.Text, TutorialMarkupKind.Key, TutorialMarkupKind.Text,
                TutorialMarkupKind.Mouse, TutorialMarkupKind.Text,
            }, kinds);
        }

        [Test]
        public void PlainTextReadsKeysAndMouseAsWords()
        {
            Assert.AreEqual("Press C, click, hold and right click", TutorialMarkup.ToPlainText("Press [C], {LMB}, {LMB-hold} and {RMB}"));
            Assert.AreEqual("Use W A S D", TutorialMarkup.ToPlainText("Use *W A S D*"));
            Assert.AreEqual("", TutorialMarkup.ToPlainText(null));
        }
    }
}

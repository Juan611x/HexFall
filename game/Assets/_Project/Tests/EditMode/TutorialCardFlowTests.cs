using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // A message with glyphs is laid out as a wrapping row of word, key and mouse tokens.
    public class TutorialCardFlowTests
    {
        private static System.Collections.Generic.IReadOnlyList<TutorialFlowToken> Flow(string markup) =>
            TutorialCardFlow.Tokenize(TutorialMarkup.Parse(markup));

        [Test]
        public void PlainTextHasNoGlyphsAndStaysASingleLabel()
        {
            Assert.IsTrue(TutorialCardFlow.IsPlain(TutorialMarkup.Parse("Walk with the mouse.")));
            Assert.IsTrue(TutorialCardFlow.IsPlain(TutorialMarkup.Parse("")));
            Assert.IsFalse(TutorialCardFlow.IsPlain(TutorialMarkup.Parse("Walk with *W A S D*")));
            Assert.IsFalse(TutorialCardFlow.IsPlain(TutorialMarkup.Parse("Press [C]")));
            Assert.IsFalse(TutorialCardFlow.IsPlain(TutorialMarkup.Parse("Click {LMB}")));
        }

        [Test]
        public void WordsKeysAndMouseGlyphsBecomeTokensInOrder()
        {
            var tokens = Flow("Press [C] to crouch {RMB}");
            Assert.AreEqual(5, tokens.Count);
            Assert.AreEqual((TutorialFlowKind.Word, "Press", true), (tokens[0].Kind, tokens[0].Text, tokens[0].SpaceAfter));
            Assert.AreEqual((TutorialFlowKind.Key, "C", true), (tokens[1].Kind, tokens[1].Text, tokens[1].SpaceAfter));
            Assert.AreEqual((TutorialFlowKind.Word, "to", true), (tokens[2].Kind, tokens[2].Text, tokens[2].SpaceAfter));
            Assert.AreEqual((TutorialFlowKind.Word, "crouch", true), (tokens[3].Kind, tokens[3].Text, tokens[3].SpaceAfter));
            Assert.AreEqual(TutorialFlowKind.Mouse, tokens[4].Kind);
            Assert.AreEqual(TutorialMouseButton.Right, tokens[4].Button);
            Assert.IsFalse(tokens[4].SpaceAfter);
        }

        [Test]
        public void BoldTextSplitsIntoBoldWords()
        {
            var tokens = Flow("Walk with *W A S D* now");
            Assert.AreEqual(new[] { "Walk", "with", "W", "A", "S", "D", "now" }, System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(tokens, t => t.Text)));
            Assert.AreEqual(TutorialFlowKind.BoldWord, tokens[2].Kind);
            Assert.AreEqual(TutorialFlowKind.BoldWord, tokens[5].Kind);
            Assert.AreEqual(TutorialFlowKind.Word, tokens[6].Kind);
        }

        [Test]
        public void PunctuationRightAfterABoldWordGetsNoGap()
        {
            var tokens = Flow("jump with *Space*. Low walls");
            Assert.AreEqual("Space", tokens[2].Text);
            Assert.IsFalse(tokens[2].SpaceAfter);
            Assert.AreEqual(".", tokens[3].Text);
            Assert.IsTrue(tokens[3].SpaceAfter);
        }

        [Test]
        public void AHeldMouseGlyphKeepsItsHoldFlag()
        {
            var tokens = Flow("Hold {LMB-hold} to charge");
            Assert.AreEqual(TutorialFlowKind.Mouse, tokens[1].Kind);
            Assert.AreEqual(TutorialMouseButton.Left, tokens[1].Button);
            Assert.IsTrue(tokens[1].Hold);
            Assert.IsTrue(tokens[1].SpaceAfter);
        }

        [Test]
        public void AGlyphFollowedByAGlyphIsSpaced()
        {
            var tokens = Flow("[W][A]");
            Assert.IsTrue(tokens[0].SpaceAfter);
            Assert.IsFalse(tokens[1].SpaceAfter);
        }

        [Test]
        public void EmptyMarkupHasNoTokens() => Assert.AreEqual(0, Flow("").Count);
    }
}

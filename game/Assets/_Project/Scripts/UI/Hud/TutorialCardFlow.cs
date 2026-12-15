using System.Collections.Generic;

namespace HexFall.UI
{
    public enum TutorialFlowKind { Word, BoldWord, Key, Mouse }

    // One item of a laid-out message: a word, a bold word, a key cap or a mouse glyph. SpaceAfter says whether
    // whitespace separated it from what follows, so punctuation glued to a word stays glued.
    public readonly struct TutorialFlowToken
    {
        public readonly TutorialFlowKind Kind;

        // The word, or the key label; empty for a mouse glyph.
        public readonly string Text;
        public readonly TutorialMouseButton Button;
        public readonly bool Hold;
        public readonly bool SpaceAfter;

        public TutorialFlowToken(TutorialFlowKind kind, string text, TutorialMouseButton button, bool hold, bool spaceAfter)
        {
            Kind = kind;
            Text = text;
            Button = button;
            Hold = hold;
            SpaceAfter = spaceAfter;
        }
    }

    // UI Toolkit has no inline layout, so a message with key caps or mouse glyphs is a wrapping row of tokens.
    public static class TutorialCardFlow
    {
        // True when the message is only text, which one wrapping label can show.
        public static bool IsPlain(IReadOnlyList<TutorialMarkupRun> runs)
        {
            foreach (var run in runs)
                if (run.Kind != TutorialMarkupKind.Text) return false;
            return true;
        }

        public static List<TutorialFlowToken> Tokenize(IReadOnlyList<TutorialMarkupRun> runs)
        {
            var tokens = new List<TutorialFlowToken>();
            for (var i = 0; i < runs.Count; i++)
            {
                var run = runs[i];
                switch (run.Kind)
                {
                    case TutorialMarkupKind.Key:
                        tokens.Add(new TutorialFlowToken(TutorialFlowKind.Key, run.Text, TutorialMouseButton.Left, false, GlyphSpaceAfter(runs, i)));
                        break;
                    case TutorialMarkupKind.Mouse:
                        tokens.Add(new TutorialFlowToken(TutorialFlowKind.Mouse, string.Empty, run.Button, run.Hold, GlyphSpaceAfter(runs, i)));
                        break;
                    default:
                        AddWords(tokens, runs, i, run.Kind == TutorialMarkupKind.Bold ? TutorialFlowKind.BoldWord : TutorialFlowKind.Word);
                        break;
                }
            }

            return tokens;
        }

        private static void AddWords(List<TutorialFlowToken> tokens, IReadOnlyList<TutorialMarkupRun> runs, int index, TutorialFlowKind kind)
        {
            var text = runs[index].Text ?? string.Empty;
            var i = 0;
            while (i < text.Length)
            {
                if (char.IsWhiteSpace(text[i]))
                {
                    i++;
                    continue;
                }

                var start = i;
                while (i < text.Length && !char.IsWhiteSpace(text[i])) i++;
                var spaceAfter = i < text.Length || NextTextStartsWithSpace(runs, index);
                tokens.Add(new TutorialFlowToken(kind, text.Substring(start, i - start), TutorialMouseButton.Left, false, spaceAfter));
            }
        }

        // A glyph is spaced from a following glyph, and from following text only when that text starts with whitespace.
        private static bool GlyphSpaceAfter(IReadOnlyList<TutorialMarkupRun> runs, int index)
        {
            if (index + 1 >= runs.Count) return false;
            var next = runs[index + 1];
            if (next.Kind == TutorialMarkupKind.Key || next.Kind == TutorialMarkupKind.Mouse) return true;
            return NextTextStartsWithSpace(runs, index);
        }

        private static bool NextTextStartsWithSpace(IReadOnlyList<TutorialMarkupRun> runs, int index)
        {
            if (index + 1 >= runs.Count) return false;
            var next = runs[index + 1];
            return (next.Kind == TutorialMarkupKind.Text || next.Kind == TutorialMarkupKind.Bold)
                   && !string.IsNullOrEmpty(next.Text) && char.IsWhiteSpace(next.Text[0]);
        }
    }
}

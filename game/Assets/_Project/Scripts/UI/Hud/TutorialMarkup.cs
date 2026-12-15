using System.Collections.Generic;
using System.Text;

namespace HexFall.UI
{
    public enum TutorialMarkupKind { Text, Bold, Key, Mouse }

    public enum TutorialMouseButton { Left, Right }

    // One piece of a parsed message: plain or bold text, a key cap, or a mouse glyph.
    public readonly struct TutorialMarkupRun
    {
        public readonly TutorialMarkupKind Kind;

        // The text, or the key label for a key cap; empty for a mouse glyph.
        public readonly string Text;
        public readonly TutorialMouseButton Button;
        public readonly bool Hold;

        private TutorialMarkupRun(TutorialMarkupKind kind, string text, TutorialMouseButton button, bool hold)
        {
            Kind = kind;
            Text = text;
            Button = button;
            Hold = hold;
        }

        public static TutorialMarkupRun Plain(string text) => new TutorialMarkupRun(TutorialMarkupKind.Text, text, TutorialMouseButton.Left, false);
        public static TutorialMarkupRun BoldText(string text) => new TutorialMarkupRun(TutorialMarkupKind.Bold, text, TutorialMouseButton.Left, false);
        public static TutorialMarkupRun KeyCap(string label) => new TutorialMarkupRun(TutorialMarkupKind.Key, label, TutorialMouseButton.Left, false);
        public static TutorialMarkupRun MouseGlyph(TutorialMouseButton button, bool hold) => new TutorialMarkupRun(TutorialMarkupKind.Mouse, string.Empty, button, hold);
    }

    // Parses card message markup: [C] key cap, {LMB} click, {LMB-hold} held left button, {RMB} right click,
    // *W A S D* bold. Anything unknown or unclosed stays literal text.
    public static class TutorialMarkup
    {
        public static IReadOnlyList<TutorialMarkupRun> Parse(string markup)
        {
            var runs = new List<TutorialMarkupRun>();
            if (string.IsNullOrEmpty(markup)) return runs;

            var text = new StringBuilder();
            var i = 0;
            while (i < markup.Length)
            {
                if (TryToken(markup, i, out var run, out var length))
                {
                    Flush(text, runs);
                    runs.Add(run);
                    i += length;
                }
                else
                {
                    text.Append(markup[i]);
                    i++;
                }
            }

            Flush(text, runs);
            return runs;
        }

        // The message without any glyphs: keys read as their label, mouse glyphs as words.
        public static string ToPlainText(string markup)
        {
            var plain = new StringBuilder();
            foreach (var run in Parse(markup))
            {
                if (run.Kind != TutorialMarkupKind.Mouse) plain.Append(run.Text);
                else if (run.Hold) plain.Append("hold");
                else plain.Append(run.Button == TutorialMouseButton.Right ? "right click" : "click");
            }

            return plain.ToString();
        }

        private static void Flush(StringBuilder text, List<TutorialMarkupRun> runs)
        {
            if (text.Length == 0) return;
            runs.Add(TutorialMarkupRun.Plain(text.ToString()));
            text.Clear();
        }

        // A token starts at start and ends at its closing mark; an unclosed or empty one is not a token.
        private static bool TryToken(string markup, int start, out TutorialMarkupRun run, out int length)
        {
            run = default;
            length = 0;
            switch (markup[start])
            {
                case '[':
                {
                    var end = markup.IndexOf(']', start + 1);
                    if (end <= start + 1) return false;
                    var label = markup.Substring(start + 1, end - start - 1);
                    if (label.IndexOf('[') >= 0) return false;
                    run = TutorialMarkupRun.KeyCap(label);
                    length = end - start + 1;
                    return true;
                }
                case '{':
                {
                    var end = markup.IndexOf('}', start + 1);
                    if (end <= start + 1) return false;
                    length = end - start + 1;
                    switch (markup.Substring(start + 1, end - start - 1))
                    {
                        case "LMB": run = TutorialMarkupRun.MouseGlyph(TutorialMouseButton.Left, false); return true;
                        case "LMB-hold": run = TutorialMarkupRun.MouseGlyph(TutorialMouseButton.Left, true); return true;
                        case "RMB": run = TutorialMarkupRun.MouseGlyph(TutorialMouseButton.Right, false); return true;
                        default: return false;
                    }
                }
                case '*':
                {
                    var end = markup.IndexOf('*', start + 1);
                    if (end <= start + 1) return false;
                    run = TutorialMarkupRun.BoldText(markup.Substring(start + 1, end - start - 1));
                    length = end - start + 1;
                    return true;
                }
                default:
                    return false;
            }
        }
    }
}

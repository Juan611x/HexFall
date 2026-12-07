using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace HexFall.UI
{
    // Draws the match HUD blocks (kill feed, scoreboard, hint, eliminated notice) into the Hud document. Rows and
    // lines are built in code from the USS classes of KillFeed.uss / Scoreboard.uss / MatchNotices.uss, so
    // restyling is a USS change; the view itself decides nothing (MatchHudPresenter does).
    public sealed class MatchHudView : IMatchHudView
    {
        private sealed class FeedLine
        {
            public VisualElement Root;
            public Label Killer;
            public VisualElement Glyph;
            public Label Victim;
        }

        private readonly VisualElement _feed;
        private readonly VisualElement _scoreboard;
        private readonly VisualElement _rows;
        private readonly Label _hint;
        private readonly Label _notice;
        private readonly Label _waiting;
        private readonly List<FeedLine> _lines = new List<FeedLine>();

        public MatchHudView(VisualElement root)
        {
            _feed = root.Q(MatchHudNames.KillFeed);
            _scoreboard = root.Q(MatchHudNames.Scoreboard);
            _rows = root.Q(MatchHudNames.ScoreboardRows);
            _hint = root.Q<Label>(MatchHudNames.Hint);
            _notice = root.Q<Label>(MatchHudNames.Notice);
            _waiting = root.Q<Label>(MatchHudNames.Waiting);
            var footer = root.Q<Label>(MatchHudNames.ScoreboardFooter);
            if (footer != null) footer.text = ScoreboardModel.Footer;
            SetScoreboardVisible(false);
            SetHintVisible(false);
            SetNoticeVisible(false);
            SetWaitingText(null);
        }

        public void ShowFeed(IReadOnlyList<KillFeedLine> lines)
        {
            if (_feed == null) return;
            while (_lines.Count < lines.Count) _lines.Add(NewLine());
            for (var i = 0; i < _lines.Count; i++)
            {
                var line = _lines[i];
                if (i >= lines.Count)
                {
                    Show(line.Root, false);
                    continue;
                }
                Fill(line, lines[i]);
            }
        }

        public void ShowScoreboard(IReadOnlyList<ScoreRow> rows)
        {
            if (_rows == null) return;
            _rows.Clear();
            for (var i = 0; i < rows.Count; i++) _rows.Add(NewRow(rows[i], i));
        }

        public void SetScoreboardVisible(bool visible) => Show(_scoreboard, visible);

        public void SetHintVisible(bool visible) => Show(_hint, visible);

        public void SetNoticeVisible(bool visible) => Show(_notice, visible);

        public void SetWaitingText(string text)
        {
            if (_waiting == null) return;
            _waiting.text = text ?? string.Empty;
            Show(_waiting, !string.IsNullOrEmpty(text));
        }

        private static void Show(VisualElement element, bool visible)
        {
            if (element != null) element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private FeedLine NewLine()
        {
            var line = new FeedLine
            {
                Root = new VisualElement { pickingMode = PickingMode.Ignore },
                Killer = Name("kill-feed__name"),
                Glyph = new VisualElement { pickingMode = PickingMode.Ignore },
                Victim = Name("kill-feed__name"),
            };
            line.Root.AddToClassList("kill-feed__line");
            line.Glyph.AddToClassList("kill-feed__glyph");
            line.Root.Add(line.Killer);
            line.Root.Add(line.Glyph);
            line.Root.Add(line.Victim);
            _feed.Add(line.Root);
            return line;
        }

        private static void Fill(FeedLine line, KillFeedLine data)
        {
            var entry = data.Entry;
            Show(line.Root, true);
            line.Root.style.opacity = data.Opacity;
            line.Root.EnableInClassList("kill-feed__line--local", entry.InvolvesLocal);

            line.Killer.text = entry.Killer;
            Show(line.Killer, entry.HasKiller);
            line.Killer.EnableInClassList("kill-feed__name--you-killer", entry.KillerIsLocal);

            line.Victim.text = entry.Victim;
            line.Victim.EnableInClassList("kill-feed__name--you-victim", entry.VictimIsLocal);

            line.Glyph.style.backgroundImage = entry.Glyph != null
                ? new StyleBackground(Background.FromTexture2D(entry.Glyph))
                : new StyleBackground(StyleKeyword.None);
        }

        private static VisualElement NewRow(ScoreRow row, int index)
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            element.AddToClassList("scoreboard__row");
            if (index % 2 == 1) element.AddToClassList("scoreboard__row--zebra");
            if (row.IsLocal) element.AddToClassList("scoreboard__row--local");
            element.Add(Cell(row.Rank.ToString(), "scoreboard__cell scoreboard__rank"));
            element.Add(Cell(row.Name, "scoreboard__cell scoreboard__name"));
            element.Add(Cell(row.Kills.ToString(), "scoreboard__cell scoreboard__num scoreboard__kills"));
            element.Add(Cell(row.Deaths.ToString(), "scoreboard__cell scoreboard__num scoreboard__deaths"));
            element.Add(Cell(row.Score.ToString(), "scoreboard__cell scoreboard__num scoreboard__score"));
            return element;
        }

        private static Label Cell(string text, string classes)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (var name in classes.Split(' ')) label.AddToClassList(name);
            return label;
        }

        private static Label Name(string className)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            return label;
        }
    }
}

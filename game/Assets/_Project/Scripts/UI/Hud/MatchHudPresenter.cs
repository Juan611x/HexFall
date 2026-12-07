using System.Collections.Generic;
using UnityEngine;

namespace HexFall.UI
{
    // What the match HUD draws on, so the presenter can be tested without a screen.
    public interface IMatchHudView
    {
        void ShowFeed(IReadOnlyList<KillFeedLine> lines);
        void ShowScoreboard(IReadOnlyList<ScoreRow> rows);
        void SetScoreboardVisible(bool visible);
        void SetHintVisible(bool visible);
        void SetNoticeVisible(bool visible);
        // The line shown while the match waits for players; null or empty hides it.
        void SetWaitingText(string text);
    }

    // Decides what the match HUD shows (kill feed, TAB scoreboard, hint, eliminated notice) and keeps the view in
    // step. Knows nothing about Netcode or UI Toolkit: the networked game pushes events and standings in.
    public sealed class MatchHudPresenter
    {
        private readonly IMatchHudView _view;
        private readonly Texture2D _skull;
        private readonly KillFeedModel _feed;
        private readonly List<ScoreRow> _rows = new List<ScoreRow>();
        private readonly List<ScoreRow> _drawnRows = new List<ScoreRow>();
        private int _drawnFeedVersion;
        private bool _matchActive;
        private bool _held;
        private bool _alive = true;
        private bool _waiting;
        private int _players;
        private int _required;

        public MatchHudPresenter(IMatchHudView view, Texture2D skull, KillFeedSettings settings)
        {
            _view = view;
            _skull = skull;
            _feed = new KillFeedModel(settings ?? new KillFeedSettings());
        }

        public KillFeedModel Feed => _feed;

        public IReadOnlyList<ScoreRow> Rows => _drawnRows;

        // True while a game with a match has switched the HUD on.
        public bool MatchActive => _matchActive;

        public bool ScoreboardVisible => _matchActive && _held;

        // True while the scoreboard is on screen: the networked game only builds standings then.
        public bool WantsStandings => ScoreboardVisible;

        public void SetMatchActive(bool active)
        {
            _matchActive = active;
            Refresh();
        }

        public void SetScoreboardHeld(bool held)
        {
            _held = held;
            Refresh();
        }

        // While the match waits for players the HUD says how many are here (shown only while the match HUD is on).
        public void SetWaiting(bool waiting, int players, int required)
        {
            _waiting = waiting;
            _players = players;
            _required = required;
            Refresh();
        }

        public void SetLocalAlive(bool alive)
        {
            _alive = alive;
            Refresh();
        }

        public void Kill(string killer, bool killerIsLocal, Texture2D spellGlyph, string victim, bool victimIsLocal, float now) =>
            _feed.Add(KillFeedEntry.Kill(killer, killerIsLocal, spellGlyph, victim, victimIsLocal, _skull), now);

        public void Fall(string victim, bool victimIsLocal, float now) =>
            _feed.Add(KillFeedEntry.Fall(victim, victimIsLocal, _skull), now);

        public void SetStandings(IReadOnlyList<ScoreInput> standings)
        {
            ScoreboardModel.Build(standings, _rows);
            if (SameRows()) return;
            _drawnRows.Clear();
            _drawnRows.AddRange(_rows);
            _view.ShowScoreboard(_drawnRows);
        }

        // Once per frame: drops expired lines and redraws the feed only when it changed or is fading.
        public void Tick(float now)
        {
            _feed.Prune(now);
            if (_feed.Version == _drawnFeedVersion && !_feed.IsFading(now)) return;
            _drawnFeedVersion = _feed.Version;
            _view.ShowFeed(_feed.Lines(now));
        }

        private bool SameRows()
        {
            if (_rows.Count != _drawnRows.Count) return false;
            for (var i = 0; i < _rows.Count; i++)
                if (!_rows[i].Equals(_drawnRows[i])) return false;
            return true;
        }

        private static string WaitingText(int players, int required)
        {
            required = Mathf.Max(1, required);
            return $"Waiting for players ({Mathf.Clamp(players, 0, required)}/{required})";
        }

        private void Refresh()
        {
            _view.SetHintVisible(_matchActive);
            _view.SetScoreboardVisible(ScoreboardVisible);
            _view.SetNoticeVisible(_matchActive && !_alive);
            _view.SetWaitingText(_matchActive && _waiting ? WaitingText(_players, _required) : null);
        }
    }
}

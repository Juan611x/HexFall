using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    public class MatchHudPresenterTests
    {
        private sealed class FakeView : IMatchHudView
        {
            public int FeedCalls;
            public List<KillFeedLine> Feed = new List<KillFeedLine>();
            public int BoardCalls;
            public List<ScoreRow> Rows = new List<ScoreRow>();
            public bool BoardVisible;
            public bool HintVisible;
            public bool NoticeVisible;
            public string WaitingText;

            public void ShowFeed(IReadOnlyList<KillFeedLine> lines)
            {
                FeedCalls++;
                Feed = new List<KillFeedLine>(lines);
            }

            public void ShowScoreboard(IReadOnlyList<ScoreRow> rows)
            {
                BoardCalls++;
                Rows = new List<ScoreRow>(rows);
            }

            public void SetScoreboardVisible(bool visible) => BoardVisible = visible;
            public void SetHintVisible(bool visible) => HintVisible = visible;
            public void SetNoticeVisible(bool visible) => NoticeVisible = visible;
            public void SetWaitingText(string text) => WaitingText = text;
        }

        private FakeView _view;
        private MatchHudPresenter _presenter;
        private Texture2D _skull;
        private Texture2D _fire;

        [SetUp]
        public void SetUp()
        {
            _view = new FakeView();
            _skull = new Texture2D(16, 16);
            _fire = new Texture2D(16, 16);
            _presenter = new MatchHudPresenter(_view, _skull, new KillFeedSettings());
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_skull);
            Object.DestroyImmediate(_fire);
        }

        [Test]
        public void Nothing_shows_until_a_match_is_running()
        {
            _presenter.SetScoreboardHeld(true);
            _presenter.SetLocalAlive(false);

            Assert.IsFalse(_view.HintVisible);
            Assert.IsFalse(_view.BoardVisible);
            Assert.IsFalse(_view.NoticeVisible);
        }

        [Test]
        public void In_a_match_the_hint_shows_and_the_scoreboard_only_while_the_key_is_held()
        {
            _presenter.SetMatchActive(true);
            Assert.IsTrue(_view.HintVisible);
            Assert.IsFalse(_view.BoardVisible, "not always visible");
            Assert.IsFalse(_presenter.WantsStandings);

            _presenter.SetScoreboardHeld(true);
            Assert.IsTrue(_view.BoardVisible);
            Assert.IsTrue(_presenter.WantsStandings);

            _presenter.SetScoreboardHeld(false);
            Assert.IsFalse(_view.BoardVisible);
        }

        [Test]
        public void Ending_the_match_hides_everything()
        {
            _presenter.SetMatchActive(true);
            _presenter.SetScoreboardHeld(true);
            _presenter.SetLocalAlive(false);

            _presenter.SetMatchActive(false);

            Assert.IsFalse(_view.HintVisible);
            Assert.IsFalse(_view.BoardVisible);
            Assert.IsFalse(_view.NoticeVisible);
        }

        [Test]
        public void The_eliminated_notice_shows_only_while_you_are_dead_in_a_match()
        {
            _presenter.SetMatchActive(true);
            Assert.IsFalse(_view.NoticeVisible);

            _presenter.SetLocalAlive(false);
            Assert.IsTrue(_view.NoticeVisible);

            _presenter.SetLocalAlive(true);
            Assert.IsFalse(_view.NoticeVisible);
        }

        [Test]
        public void Standings_become_ranked_rows_on_the_view()
        {
            _presenter.SetMatchActive(true);
            _presenter.SetScoreboardHeld(true);

            _presenter.SetStandings(new[] { new ScoreInput("Ana", 0, 1, false), new ScoreInput("Me", 2, 0, true) });

            Assert.AreEqual(2, _view.Rows.Count);
            Assert.AreEqual("Me (you)", _view.Rows[0].Name);
            Assert.AreEqual(200, _view.Rows[0].Score);
        }

        [Test]
        public void The_same_standings_do_not_redraw_the_scoreboard()
        {
            _presenter.SetMatchActive(true);
            _presenter.SetScoreboardHeld(true);
            var standings = new[] { new ScoreInput("Ana", 1, 0, false) };
            _presenter.SetStandings(standings);
            var calls = _view.BoardCalls;

            _presenter.SetStandings(standings);
            Assert.AreEqual(calls, _view.BoardCalls);

            _presenter.SetStandings(new[] { new ScoreInput("Ana", 2, 0, false) });
            Assert.AreEqual(calls + 1, _view.BoardCalls);
        }

        [Test]
        public void A_kill_reaches_the_feed_and_expires()
        {
            _presenter.Kill("Ana", false, _fire, "Bo", false, 10f);
            _presenter.Tick(10f);
            Assert.AreEqual(1, _view.Feed.Count);
            Assert.AreSame(_fire, _view.Feed[0].Entry.Glyph);

            _presenter.Tick(17f);
            Assert.AreEqual(0, _view.Feed.Count, "gone after the lifetime");
        }

        [Test]
        public void A_fall_shows_the_skull_and_the_victim()
        {
            _presenter.Fall("Bo", true, 0f);
            _presenter.Tick(0f);

            Assert.AreEqual(1, _view.Feed.Count);
            Assert.IsFalse(_view.Feed[0].Entry.HasKiller);
            Assert.AreSame(_skull, _view.Feed[0].Entry.Glyph);
        }

        [Test]
        public void A_kill_without_a_spell_glyph_shows_the_skull()
        {
            _presenter.Kill("Ana", false, null, "Bo", false, 0f);
            _presenter.Tick(0f);

            Assert.AreSame(_skull, _view.Feed[0].Entry.Glyph);
        }

        [Test]
        public void An_idle_feed_is_not_redrawn_every_tick()
        {
            _presenter.Tick(0f);
            _presenter.Tick(0.1f);
            Assert.AreEqual(0, _view.FeedCalls, "nothing to show, nothing drawn");

            _presenter.Kill("Ana", false, _fire, "Bo", false, 0.1f);
            _presenter.Tick(0.1f);
            var calls = _view.FeedCalls;
            _presenter.Tick(0.2f);
            Assert.AreEqual(calls, _view.FeedCalls, "no change in the steady part of a line's life");
        }

        [Test]
        public void The_fade_redraws_the_line_while_it_fades()
        {
            _presenter.Kill("Ana", false, _fire, "Bo", false, 0f);
            _presenter.Tick(0f);
            var calls = _view.FeedCalls;

            _presenter.Tick(5.5f);

            Assert.Greater(_view.FeedCalls, calls);
            Assert.Less(_view.Feed[0].Opacity, 1f);
        }

        [Test]
        public void While_waiting_the_hud_says_how_many_players_are_here()
        {
            _presenter.SetMatchActive(true);
            _presenter.SetWaiting(true, 1, 2);
            Assert.AreEqual("Waiting for players (1/2)", _view.WaitingText);

            _presenter.SetWaiting(true, 2, 2);
            Assert.AreEqual("Waiting for players (2/2)", _view.WaitingText);
        }

        [Test]
        public void The_waiting_line_is_hidden_once_the_match_runs()
        {
            _presenter.SetMatchActive(true);
            _presenter.SetWaiting(true, 1, 2);
            _presenter.SetWaiting(false, 2, 2);
            Assert.IsNull(_view.WaitingText);
        }

        [Test]
        public void The_waiting_line_needs_the_match_hud_to_be_on()
        {
            _presenter.SetWaiting(true, 1, 2);
            Assert.IsNull(_view.WaitingText, "no match HUD, no line");

            _presenter.SetMatchActive(true);
            Assert.AreEqual("Waiting for players (1/2)", _view.WaitingText, "it shows as soon as the HUD is on");

            _presenter.SetMatchActive(false);
            Assert.IsNull(_view.WaitingText);
        }

        [Test]
        public void The_waiting_line_never_shows_a_count_past_the_requirement_or_below_zero()
        {
            _presenter.SetMatchActive(true);
            _presenter.SetWaiting(true, -3, 2);
            Assert.AreEqual("Waiting for players (0/2)", _view.WaitingText);
            _presenter.SetWaiting(true, 5, 2);
            Assert.AreEqual("Waiting for players (2/2)", _view.WaitingText);
        }
    }
}
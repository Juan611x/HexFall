using System;

namespace HexFall.UI
{
    public sealed class LobbyPresenter : IDisposable, ITickable
    {
        private readonly ILobbyView _view;
        private readonly ScreenRouter _router;
        private readonly IAuthService _auth;
        private readonly SessionState _session;
        private readonly IMatchmaker _matchmaker;
        private readonly IMatchLauncher _launcher;
        private readonly Action _openTutorial;
        private readonly Action _openSettings;
        private readonly MatchSearchTimer _timer = new MatchSearchTimer();
        private string _shownTime;
        // Identifies the running search; 0 when idle. Answers from an older search are ignored.
        private int _search;
        private int _nextSearch;
        private bool _launched;

        public LobbyPresenter(ILobbyView view, ScreenRouter router, IAuthService auth, SessionState session,
            IMatchmaker matchmaker, IMatchLauncher launcher, Action openTutorial, string notice = null,
            Action openSettings = null)
        {
            _view = view;
            _router = router;
            _auth = auth;
            _session = session;
            _matchmaker = matchmaker;
            _launcher = launcher;
            _openTutorial = openTutorial;
            _openSettings = openSettings;
            _view.FindMatchRequested += OnFindMatch;
            _view.CancelSearchRequested += OnCancel;
            _view.HowToPlayRequested += OnHowToPlay;
            _view.SettingsRequested += OnSettings;
            _view.LogOutRequested += OnLogOut;

            _view.ShowPlayer(_session.Current);
            _view.ShowSearching(false);
            if (!string.IsNullOrEmpty(notice)) _view.ShowError(notice);
        }

        public void Dispose()
        {
            StopSearch();
            _view.FindMatchRequested -= OnFindMatch;
            _view.CancelSearchRequested -= OnCancel;
            _view.HowToPlayRequested -= OnHowToPlay;
            _view.SettingsRequested -= OnSettings;
            _view.LogOutRequested -= OnLogOut;
        }

        public void Tick(float deltaSeconds)
        {
            if (!_timer.IsSearching) return;
            _timer.Tick(deltaSeconds);
            ShowTime();
        }

        private void ShowTime()
        {
            if (_timer.Label == _shownTime) return;
            _shownTime = _timer.Label;
            _view.SetSearchTime(_shownTime);
        }

        private void OnFindMatch()
        {
            var search = ++_nextSearch;
            _search = search;
            _launched = false;
            _timer.Start();
            _shownTime = null;
            _view.ClearError();
            _view.ShowSearching(true);
            ShowTime();
            _matchmaker.FindMatch(_session.Current, result => OnMatchAnswer(search, result));
        }

        private void OnMatchAnswer(int search, MatchResult result)
        {
            if (search != _search) return;
            if (!result.Success)
            {
                Fail(search, result.Error);
                return;
            }

            // The launcher takes the player out of the menu; the searching state stays until then.
            _launched = true;
            _launcher.Launch(result.Ticket, _session.Current, error => Fail(search, error));
        }

        private void Fail(int search, string error)
        {
            if (search != _search) return;
            _search = 0;
            _timer.Cancel();
            _view.ShowSearching(false);
            _view.ShowError(error);
        }

        private void OnCancel()
        {
            StopSearch();
            _view.ShowSearching(false);
        }

        // Abandons a running search: the matchmaker's while it looks, the launcher's once a match was found.
        private void StopSearch()
        {
            _timer.Cancel();
            if (_search == 0) return;
            _search = 0;
            if (_launched) _launcher.Cancel();
            else _matchmaker.Cancel();
        }

        // The tutorial replaces the menu, so a running search is abandoned first.
        private void OnHowToPlay()
        {
            OnCancel();
            _openTutorial();
        }

        // The options open over the lobby, so a running search goes on behind them.
        private void OnSettings() => _openSettings?.Invoke();

        private void OnLogOut()
        {
            StopSearch();
            // The local session is forgotten at once; revoking it on the server is best effort.
            _auth.LogOut(() => { });
            _session.Clear();
            _router.ResetTo(ScreenId.Title);
        }
    }
}

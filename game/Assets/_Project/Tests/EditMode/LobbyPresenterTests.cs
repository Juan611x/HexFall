using System;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class LobbyPresenterTests
    {
        private sealed class FakeLobbyView : ILobbyView
        {
            public event Action FindMatchRequested;
            public event Action CancelSearchRequested;
            public event Action LeaderboardRequested;
            public event Action HowToPlayRequested;
            public event Action SettingsRequested;
            public event Action LogOutRequested;

            public PlayerSession Player;
            public bool Searching;
            public string SearchTime;
            public string Error;
            public int ClearedErrors;

            public void ShowPlayer(PlayerSession player) => Player = player;
            public void ShowSearching(bool searching) => Searching = searching;
            public void SetSearchTime(string label) => SearchTime = label;
            public void ShowError(string message) => Error = message;
            public void ClearError() { Error = null; ClearedErrors++; }

            public void RaiseFind() => FindMatchRequested?.Invoke();
            public void RaiseCancel() => CancelSearchRequested?.Invoke();
            public void RaiseLeaderboard() => LeaderboardRequested?.Invoke();
            public void RaiseHowToPlay() => HowToPlayRequested?.Invoke();
            public void RaiseSettings() => SettingsRequested?.Invoke();
            public void RaiseLogOut() => LogOutRequested?.Invoke();
        }

        private sealed class SpyAuth : IAuthService
        {
            public int LogOuts;
            public void LogOut(Action done) { LogOuts++; done(); }
            public void SignUp(string name, string email, string password, Action<AuthResult> done) { }
            public void Verify(string email, string code, Action<AuthResult> done) { }
            public void ResendCode(string email, Action<AuthResult> done) { }
            public void LogIn(string email, string password, Action<AuthResult> done) { }
            public void Guest(string name, Action<AuthResult> done) { }
            public void RequestPasswordReset(string email, Action<AuthResult> done) { }
            public void ConfirmPasswordReset(string email, string code, string newPassword, Action<AuthResult> done) { }
            public void Restore(Action<AuthResult> done) { }
        }

        private sealed class FakeMatchmaker : IMatchmaker
        {
            public int Searches;
            public int Cancels;
            public PlayerSession SearchedFor;
            public Action<MatchResult> Pending;

            public void FindMatch(PlayerSession player, Action<MatchResult> done)
            {
                Searches++;
                SearchedFor = player;
                Pending = done;
            }

            public void Cancel() => Cancels++;
            public void Answer(MatchResult result) => Pending(result);
        }

        private sealed class SpyLauncher : IMatchLauncher
        {
            public int Launches;
            public MatchTicket Ticket;
            public PlayerSession Player;
            public Action<string> Failed;
            public int Cancels;

            public void Cancel() => Cancels++;

            public void Launch(MatchTicket ticket, PlayerSession player, Action<string> failed)
            {
                Launches++;
                Ticket = ticket;
                Player = player;
                Failed = failed;
            }
        }

        private FakeLobbyView _view;
        private ScreenRouter _router;
        private SessionState _state;
        private SpyAuth _auth;
        private FakeMatchmaker _matchmaker;
        private SpyLauncher _launcher;
        private LobbyPresenter _presenter;
        private int _tutorialOpens;
        private int _settingsOpens;

        [SetUp]
        public void SetUp()
        {
            _router = new ScreenRouter(ScreenId.Title);
            _router.Navigate(ScreenId.Login);
            _router.ResetTo(ScreenId.Lobby);
            _state = new SessionState { Current = new PlayerSession("Ash_Mage", false) };
            _view = new FakeLobbyView();
            _auth = new SpyAuth();
            _matchmaker = new FakeMatchmaker();
            _launcher = new SpyLauncher();
            _tutorialOpens = 0;
            _settingsOpens = 0;
            _presenter = new LobbyPresenter(_view, _router, _auth, _state, _matchmaker, _launcher, () => _tutorialOpens++,
                openSettings: () => _settingsOpens++);
        }

        [Test]
        public void ShowsPlayerAndIdleState()
        {
            Assert.AreSame(_state.Current, _view.Player);
            Assert.IsFalse(_view.Searching);
        }

        [Test]
        public void FindMatchStartsSearchingFromZero()
        {
            _view.RaiseFind();
            Assert.IsTrue(_view.Searching);
            Assert.AreEqual("0:00", _view.SearchTime);
        }

        [Test]
        public void TickAdvancesSearchLabel()
        {
            _view.RaiseFind();
            _presenter.Tick(7.4f);
            Assert.AreEqual("0:07", _view.SearchTime);
        }

        [Test]
        public void TickWhileIdleDoesNotTouchTheLabel()
        {
            _presenter.Tick(5f);
            Assert.IsNull(_view.SearchTime);
        }

        [Test]
        public void CancelReturnsToIdleAndNextSearchRestartsAtZero()
        {
            _view.RaiseFind();
            _presenter.Tick(12f);
            _view.RaiseCancel();
            Assert.IsFalse(_view.Searching);
            _view.RaiseFind();
            Assert.AreEqual("0:00", _view.SearchTime);
        }

        [Test]
        public void LogOutClearsSessionAndBackStackAndGoesToTitle()
        {
            _view.RaiseFind();
            _view.RaiseLogOut();
            Assert.AreEqual(ScreenId.Title, _router.Current);
            Assert.IsFalse(_router.CanGoBack);
            Assert.IsNull(_state.Current);
        }

        [Test]
        public void LogOutAsksTheAuthServiceToEndTheSession()
        {
            _view.RaiseLogOut();
            Assert.AreEqual(1, _auth.LogOuts);
        }

        [Test]
        public void LeaderboardHowToPlayAndSettingsDoNotNavigate()
        {
            _view.RaiseLeaderboard();
            _view.RaiseHowToPlay();
            _view.RaiseSettings();
            Assert.AreEqual(ScreenId.Lobby, _router.Current);
        }

        [Test]
        public void SettingsOpensTheOptionsWithoutDroppingARunningSearch()
        {
            _view.RaiseFind();

            _view.RaiseSettings();

            Assert.AreEqual(1, _settingsOpens);
            Assert.IsTrue(_view.Searching);
            Assert.AreEqual(0, _matchmaker.Cancels);
        }

        [Test]
        public void SettingsAfterDisposeOpensNothing()
        {
            _presenter.Dispose();

            _view.RaiseSettings();

            Assert.AreEqual(0, _settingsOpens);
        }

        [Test]
        public void HowToPlayOpensTheTutorial()
        {
            _view.RaiseHowToPlay();
            Assert.AreEqual(1, _tutorialOpens);
        }

        [Test]
        public void HowToPlayWhileSearchingCancelsTheSearch()
        {
            _view.RaiseFind();
            _view.RaiseHowToPlay();
            Assert.AreEqual(1, _matchmaker.Cancels);
            Assert.IsFalse(_view.Searching);
            Assert.AreEqual(1, _tutorialOpens);
        }

        [Test]
        public void HowToPlayAfterDisposeDoesNotOpenTheTutorial()
        {
            _presenter.Dispose();
            _view.RaiseHowToPlay();
            Assert.AreEqual(0, _tutorialOpens);
        }

        [Test]
        public void DisposeStopsReactingToViewEvents()
        {
            _presenter.Dispose();
            _view.RaiseFind();
            Assert.IsFalse(_view.Searching);
        }

        [Test]
        public void FindMatchAsksTheMatchmakerForTheSignedInPlayer()
        {
            _view.RaiseFind();
            Assert.AreEqual(1, _matchmaker.Searches);
            Assert.AreSame(_state.Current, _matchmaker.SearchedFor);
        }

        [Test]
        public void FoundMatchLaunchesAndKeepsTheSearchingState()
        {
            var ticket = new MatchTicket("192.168.1.20", 9000);
            _view.RaiseFind();
            _matchmaker.Answer(MatchResult.Ok(ticket));
            Assert.AreEqual(1, _launcher.Launches);
            Assert.AreSame(ticket, _launcher.Ticket);
            Assert.AreSame(_state.Current, _launcher.Player);
            Assert.IsTrue(_view.Searching);
            Assert.IsNull(_view.Error);
        }

        [Test]
        public void MatchmakerFailureReturnsToIdleWithTheError()
        {
            _view.RaiseFind();
            _presenter.Tick(3f);
            _matchmaker.Answer(MatchResult.Fail("No server found."));
            Assert.IsFalse(_view.Searching);
            Assert.AreEqual("No server found.", _view.Error);
            Assert.AreEqual(0, _launcher.Launches);
            _presenter.Tick(1f);
            _view.RaiseFind();
            Assert.AreEqual("0:00", _view.SearchTime);
        }

        [Test]
        public void LauncherFailureReturnsToIdleWithTheError()
        {
            _view.RaiseFind();
            _matchmaker.Answer(MatchResult.Ok(new MatchTicket("127.0.0.1", 7777)));
            _launcher.Failed("Could not connect.");
            Assert.IsFalse(_view.Searching);
            Assert.AreEqual("Could not connect.", _view.Error);
        }

        [Test]
        public void NewSearchClearsThePreviousError()
        {
            _view.RaiseFind();
            _matchmaker.Answer(MatchResult.Fail("No server found."));
            _view.RaiseFind();
            Assert.IsNull(_view.Error);
            Assert.IsTrue(_view.Searching);
        }

        [Test]
        public void CancelStopsTheMatchmakerSearch()
        {
            _view.RaiseFind();
            _view.RaiseCancel();
            Assert.AreEqual(1, _matchmaker.Cancels);
        }

        [Test]
        public void AnswerAfterCancelIsIgnored()
        {
            _view.RaiseFind();
            _view.RaiseCancel();
            _matchmaker.Answer(MatchResult.Ok(new MatchTicket("127.0.0.1", 7777)));
            Assert.AreEqual(0, _launcher.Launches);
            Assert.IsFalse(_view.Searching);
        }

        [Test]
        public void FailureAfterCancelShowsNoError()
        {
            _view.RaiseFind();
            _view.RaiseCancel();
            _matchmaker.Answer(MatchResult.Fail("late"));
            Assert.IsNull(_view.Error);
        }

        [Test]
        public void LogOutWhileSearchingCancelsTheSearch()
        {
            _view.RaiseFind();
            _view.RaiseLogOut();
            Assert.AreEqual(1, _matchmaker.Cancels);
        }

        [Test]
        public void DisposeCancelsARunningSearch()
        {
            _view.RaiseFind();
            _presenter.Dispose();
            Assert.AreEqual(1, _matchmaker.Cancels);
        }

        [Test]
        public void DisposeWhileIdleDoesNotTouchTheMatchmaker()
        {
            _presenter.Dispose();
            Assert.AreEqual(0, _matchmaker.Cancels);
        }

        [Test]
        public void DisposeAfterLaunchCancelsTheLaunchNotTheMatchmaker()
        {
            _view.RaiseFind();
            _matchmaker.Answer(MatchResult.Ok(new MatchTicket("127.0.0.1", 7777)));
            _presenter.Dispose();
            Assert.AreEqual(0, _matchmaker.Cancels);
            Assert.AreEqual(1, _launcher.Cancels);
        }

        [Test]
        public void CancelAfterLaunchCancelsTheLaunchAndReturnsToIdle()
        {
            _view.RaiseFind();
            _matchmaker.Answer(MatchResult.Ok(new MatchTicket("127.0.0.1", 7777)));
            _view.RaiseCancel();
            Assert.AreEqual(1, _launcher.Cancels);
            Assert.AreEqual(0, _matchmaker.Cancels);
            Assert.IsFalse(_view.Searching);
        }

        [Test]
        public void LogOutAfterLaunchCancelsTheLaunch()
        {
            _view.RaiseFind();
            _matchmaker.Answer(MatchResult.Ok(new MatchTicket("127.0.0.1", 7777)));
            _view.RaiseLogOut();
            Assert.AreEqual(1, _launcher.Cancels);
        }

        [Test]
        public void CancelBeforeAnyLaunchDoesNotTouchTheLauncher()
        {
            _view.RaiseFind();
            _view.RaiseCancel();
            Assert.AreEqual(0, _launcher.Cancels);
        }

        [Test]
        public void LauncherFailureAfterCancelIsIgnored()
        {
            _view.RaiseFind();
            _matchmaker.Answer(MatchResult.Ok(new MatchTicket("127.0.0.1", 7777)));
            _view.RaiseCancel();
            _launcher.Failed("late");
            Assert.IsNull(_view.Error);
        }

        [Test]
        public void ALauncherFailureEndsTheLaunchSoDisposeDoesNotCancelIt()
        {
            _view.RaiseFind();
            _matchmaker.Answer(MatchResult.Ok(new MatchTicket("127.0.0.1", 7777)));
            _launcher.Failed("Could not connect.");
            _presenter.Dispose();
            Assert.AreEqual(0, _launcher.Cancels);
        }

        [Test]
        public void ANoticeGivenAtStartIsShown()
        {
            _presenter.Dispose();
            _view = new FakeLobbyView();
            _presenter = new LobbyPresenter(_view, _router, _auth, _state, _matchmaker, _launcher, () => _tutorialOpens++, "Disconnected from the match server.");
            Assert.AreEqual("Disconnected from the match server.", _view.Error);
            Assert.IsFalse(_view.Searching);
        }

        [Test]
        public void WithoutANoticeNoErrorIsShown()
        {
            Assert.IsNull(_view.Error);
        }

        [Test]
        public void LauncherFailureAfterDisposeIsIgnored()
        {
            _view.RaiseFind();
            _matchmaker.Answer(MatchResult.Ok(new MatchTicket("127.0.0.1", 7777)));
            _presenter.Dispose();
            _launcher.Failed("late");
            Assert.IsNull(_view.Error);
        }
    }
}

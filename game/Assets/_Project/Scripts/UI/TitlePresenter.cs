using System;

namespace HexFall.UI
{
    public sealed class TitlePresenter : IDisposable
    {
        private readonly ITitleView _view;
        private readonly ScreenRouter _router;
        private readonly Action _openSettings;

        public TitlePresenter(ITitleView view, ScreenRouter router, Action openSettings)
        {
            _view = view;
            _router = router;
            _openSettings = openSettings;
            _view.LoginRequested += OnLogin;
            _view.CreateAccountRequested += OnCreateAccount;
            _view.GuestRequested += OnGuest;
            _view.SettingsRequested += OnSettings;
        }

        public void Dispose()
        {
            _view.LoginRequested -= OnLogin;
            _view.CreateAccountRequested -= OnCreateAccount;
            _view.GuestRequested -= OnGuest;
            _view.SettingsRequested -= OnSettings;
        }

        private void OnLogin() => _router.Navigate(ScreenId.Login);
        private void OnCreateAccount() => _router.Navigate(ScreenId.Register);
        private void OnGuest() => _router.Navigate(ScreenId.Guest);
        private void OnSettings() => _openSettings();
    }
}

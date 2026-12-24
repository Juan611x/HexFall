using System;
using UnityEngine.UIElements;

namespace HexFall.UI
{
    // The options menu over the menu screens, opened by the gear they all share. There is no game behind it, so
    // it only holds back the screen underneath, or keyboard and gamepad could still reach it.
    public sealed class LobbyOptionsMenu : IDisposable, ITickable
    {
        private readonly OptionsMenuView _view;
        private readonly OptionsMenuPresenter _menu;
        private readonly VisualElement _screen;
        private readonly VisualElement _back;
        private readonly Button _gear;

        public LobbyOptionsMenu(VisualElement layoutRoot, SoundSettings sound, ControlSettings controls,
            DisplaySettings display, IFullscreen fullscreen)
        {
            _screen = layoutRoot.Q<VisualElement>("screen-content");
            _back = layoutRoot.Q<VisualElement>("back-button");
            _gear = layoutRoot.Q<Button>("settings-button");
            _view = new OptionsMenuView(layoutRoot);
            _menu = new OptionsMenuPresenter(_view, OptionsContext.Lobby, sound, controls, display, fullscreen);
            _menu.Opened += HoldBackTheScreen;
            _menu.Closed += GiveBackTheScreen;
            _gear.clicked += Open;
            _gear.SetVisible(true);
        }

        internal Func<int> Frame
        {
            set => _view.Frame = value;
        }

        public bool IsOpen => _menu.IsOpen;

        public void Open() => _menu.Open();

        public void Close() => _menu.Close();

        public void Tick(float deltaSeconds) => _menu.Tick(deltaSeconds);

        public void Dispose()
        {
            _gear.clicked -= Open;
            _gear.SetVisible(false);
            _menu.Close();
            _menu.Dispose();
            _view.Dispose();
        }

        private void HoldBackTheScreen() => SetScreenEnabled(false);

        private void GiveBackTheScreen() => SetScreenEnabled(true);

        private void SetScreenEnabled(bool enabled)
        {
            _screen.SetEnabled(enabled);
            _back.SetEnabled(enabled);
            _gear.SetEnabled(enabled);
        }
    }
}

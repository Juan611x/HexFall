using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace HexFall.UI
{
    // The options menu over a running game (a match or the tutorial), opened by Esc, a gamepad's Start or a lost
    // pointer lock. It holds back the wizard's input and frees the cursor; the game goes on behind it.
    [RequireComponent(typeof(UIDocument))]
    public sealed class GameOptionsMenu : MonoBehaviour
    {
        [SerializeField] private OptionsContext context = OptionsContext.Match;

        // Replaced by tests: the frame count does not advance in edit mode.
        internal Func<int> Frame = () => Time.frameCount;

        // Replaced by tests, which run with graphics.
        internal Func<bool> HasGraphics = () => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        private readonly PointerLockWatcher _watcher = new PointerLockWatcher();
        private OptionsMenuView _view;
        private OptionsMenuPresenter _menu;
        private InputAction _openPress;
        private InputAction _retryLock;
        private int _closedFrame = -1;

        internal OptionsContext Context
        {
            set => context = value;
        }

        internal bool IsOpen => _menu != null && _menu.IsOpen;

        private void OnEnable() => Build();

        private void OnDisable() => TearDown();

        private void Update() => Tick(Time.unscaledDeltaTime);

        internal void Build()
        {
            // The dedicated server loads the arena too, with nothing to draw on and nobody to listen to.
            if (_menu != null || !HasGraphics()) return;
            var root = GetComponent<UIDocument>().rootVisualElement;
            if (root == null) return;

            _view = new OptionsMenuView(root) { Frame = () => Frame() };
            _menu = new OptionsMenuPresenter(_view, context, GameSettings.Sound, GameSettings.Controls,
                GameSettings.Display, new ScreenFullscreen());
            _menu.Opened += OnOpened;
            _menu.Closed += OnClosed;
            _menu.LeaveRequested += OnLeaveRequested;

            _openPress = new InputAction("Options", InputActionType.Button, "<Keyboard>/escape");
            _openPress.AddBinding("<Gamepad>/start");
            _openPress.performed += OnOpenPressed;
            _openPress.Enable();
            // Pass-through: a button action would ignore a click while a key is held down.
            _retryLock = new InputAction("RetryLock", InputActionType.PassThrough, "<Mouse>/leftButton");
            _retryLock.AddBinding("<Keyboard>/anyKey");
            _retryLock.performed += OnRetryLock;
            _retryLock.Enable();
        }

        internal void TearDown()
        {
            if (_menu == null) return;
            _openPress.Disable();
            _openPress.Dispose();
            _retryLock.Disable();
            _retryLock.Dispose();
            // The gate is static and would stay blocked for good. Closing opens it only if this menu was open, so
            // another blocker is left alone.
            _menu.Close();
            _menu.Dispose();
            _view.Dispose();
            _menu = null;
            _view = null;
        }

        internal void Tick(float deltaSeconds)
        {
            if (_menu == null) return;
            _menu.Tick(deltaSeconds);
            if (_watcher.Tick(GameCursor.Wanted, GameCursor.IsLocked, deltaSeconds)) Open();
        }

        private void OnOpenPressed(InputAction.CallbackContext press)
        {
            if (_menu.IsOpen)
            {
                // Esc and a gamepad's cancel already step back through the view; Start is only heard here.
                if (press.control.device is Gamepad) _menu.Close();
            }
            // The press that just closed the menu through the panel must not open it again.
            else if (Frame() != _closedFrame)
            {
                Open();
            }
        }

        // Not behind the loading screen, where nobody would see it.
        private void Open()
        {
            if (!SceneTransition.HoldsInput) _menu.Open();
        }

        // A browser only grants a refused lock again on a user gesture, and Esc, which closes the menu, is not one:
        // the next click or key is.
        private void OnRetryLock(InputAction.CallbackContext press)
        {
            // A pass-through action also reports the release.
            if (!press.ReadValueAsButton()) return;
            if (press.control.device is Keyboard keyboard && keyboard.escapeKey.isPressed) return;
            if (!_menu.IsOpen && GameCursor.Wanted && !GameCursor.IsLocked) GameCursor.Request(true);
        }

        private void OnOpened()
        {
            LocalInputGate.SetBlocked(true);
            // There may be no local player yet to free it.
            GameCursor.Request(false);
            // This release is ours: the watcher must not take a lock asked for right after for a held one.
            _watcher.Tick(false, false, 0f);
        }

        // The player's input reader locks the cursor again when the gate opens.
        private void OnClosed()
        {
            _closedFrame = Frame();
            LocalInputGate.SetBlocked(false);
        }

        private void OnLeaveRequested()
        {
            var exit = GetComponent<IGameExit>();
            if (exit == null)
            {
                Debug.LogError("GameOptionsMenu has no IGameExit next to it: cannot return to the lobby.", this);
                return;
            }

            // Closing first: opening the gate locks the cursor, and the exit frees it afterwards.
            _menu.Close();
            exit.ReturnToLobby();
        }
    }
}

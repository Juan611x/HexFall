using System;
using HexFall.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HexFall.Player
{
    // Reads the Scoreboard action (TAB, gamepad Select) and holds the match HUD's scoreboard open while it is down.
    // It lives on the Hud, not on the wizard, and runs its own copy of the controls: PlayerInput is switched off
    // while the wizard is dead, and a dead player wants the standings most.
    public sealed class ScoreboardInput : MonoBehaviour
    {
        private const string ActionPath = "Player/Scoreboard";

        [SerializeField] private InputActionAsset controls;

        private InputActionAsset _copy;
        private InputAction _action;
        private MatchHud _hud;

        public bool Held { get; private set; }

        public event Action<bool> HeldChanged;

        public void SetControls(InputActionAsset asset) => controls = asset;

        private void OnEnable() => StartListening();

        private void OnDisable() => StopListening();

        public void StartListening()
        {
            if (_action != null || controls == null) return;
            _copy = Instantiate(controls);
            _action = _copy.FindAction(ActionPath, false);
            if (_action == null)
            {
                Release();
                return;
            }
            _hud = GetComponent<MatchHud>();
            _action.started += OnStarted;
            _action.canceled += OnCanceled;
            _action.Enable();
            LocalInputGate.BlockedChanged += OnBlockedChanged;
        }

        public void StopListening()
        {
            LocalInputGate.BlockedChanged -= OnBlockedChanged;
            if (_action != null)
            {
                _action.started -= OnStarted;
                _action.canceled -= OnCanceled;
                _action.Disable();
            }
            _action = null;
            Release();
            Set(false);
        }

        private void Release()
        {
            if (_copy == null) return;
            if (Application.isPlaying) Destroy(_copy);
            else DestroyImmediate(_copy);
            _copy = null;
        }

        private void OnStarted(InputAction.CallbackContext context) => Set(!LocalInputGate.Blocked);

        private void OnCanceled(InputAction.CallbackContext context) => Set(false);

        // A menu opening over the standings puts them away.
        private void OnBlockedChanged(bool blocked)
        {
            if (blocked) Set(false);
        }

        private void Set(bool held)
        {
            if (Held == held) return;
            Held = held;
            if (_hud != null) _hud.SetScoreboardHeld(held);
            HeldChanged?.Invoke(held);
        }
    }
}

using HexFall.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HexFall.Player.Locomotion
{
    // Receives Move, Look, Jump, Sprint and Crouch from PlayerInput (Send Messages) and exposes them as plain
    // values. IsMouseLook is true while the active control scheme is KeyboardMouse, which is how the
    // look delta is told apart (a mouse delta is per frame, a stick value is a rate). Also locks the
    // cursor while the game has focus. While LocalInputGate is blocked it reads as idle and leaves the cursor
    // free; it keeps receiving, so a key still held when the gate opens works without a new press.
    [RequireComponent(typeof(PlayerInput))]
    public sealed class PlayerInputReader : MonoBehaviour
    {
        private const string KeyboardMouseScheme = "KeyboardMouse";

        [SerializeField] private bool lockCursor = true;

        private PlayerInput _playerInput;
        private bool _jumpPressed;
        private bool _crouchPressed;
        private Vector2 _move;
        private Vector2 _look;
        private bool _sprint;

        public Vector2 Move => LocalInputGate.Blocked ? Vector2.zero : _move;
        public Vector2 Look => LocalInputGate.Blocked ? Vector2.zero : _look;
        public bool Sprint => !LocalInputGate.Blocked && _sprint;

        public bool IsMouseLook => _playerInput != null && _playerInput.currentControlScheme == KeyboardMouseScheme;

        private void Awake()
        {
            _playerInput = GetComponent<PlayerInput>();
        }

        private void OnEnable()
        {
            LocalInputGate.BlockedChanged += OnBlockedChanged;
            ApplyCursorLock(lockCursor);
        }

        // Release the cursor when the reader goes away (menus, pause, scene unload).
        private void OnDisable()
        {
            LocalInputGate.BlockedChanged -= OnBlockedChanged;
            ForgetPresses();
            ApplyCursorLock(false);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            ApplyCursorLock(hasFocus && lockCursor);
        }

        public void OnMove(InputValue value) => _move = value.Get<Vector2>();

        public void OnLook(InputValue value) => _look = value.Get<Vector2>();

        public void OnJump(InputValue value)
        {
            if (value.isPressed && !LocalInputGate.Blocked) _jumpPressed = true;
        }

        public void OnSprint(InputValue value) => _sprint = value.isPressed;

        public void OnCrouch(InputValue value)
        {
            if (value.isPressed && !LocalInputGate.Blocked) _crouchPressed = true;
        }

        // True once per press.
        public bool ConsumeJumpPressed()
        {
            var pressed = _jumpPressed;
            _jumpPressed = false;
            return pressed;
        }

        // True once per press.
        public bool ConsumeCrouchPressed()
        {
            var pressed = _crouchPressed;
            _crouchPressed = false;
            return pressed;
        }

        // False on a copy that does not belong to this machine's player (a remote player), so its lifecycle
        // never locks or releases the cursor of the local player.
        // Gaining control while already enabled locks the cursor right away (OnEnable already ran).
        public bool ControlsCursor
        {
            get => _controlsCursor;
            set
            {
                var gained = value && !_controlsCursor;
                _controlsCursor = value;
                if (gained && isActiveAndEnabled) ApplyCursorLock(lockCursor);
            }
        }

        private bool _controlsCursor = true;

        // Test seam: receives the lock requests instead of the cursor, which the Editor does not lock
        // outside play mode. Null in production.
        internal System.Action<bool> CursorSeam { get; set; }

        private void OnBlockedChanged(bool blocked)
        {
            // A press the motor had not consumed yet must not fire when the gate opens again.
            ForgetPresses();
            ApplyCursorLock(lockCursor);
        }

        private void ForgetPresses()
        {
            _jumpPressed = false;
            _crouchPressed = false;
        }

        // Every lock goes through here (enable, focus, gained control), so none of them can take the cursor
        // while the gate is blocked.
        private void ApplyCursorLock(bool locked)
        {
            if (!ControlsCursor) return;
            locked &= !LocalInputGate.Blocked;
            if (CursorSeam != null)
            {
                CursorSeam(locked);
                return;
            }

            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}

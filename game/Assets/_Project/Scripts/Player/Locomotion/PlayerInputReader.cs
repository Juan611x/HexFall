using UnityEngine;
using UnityEngine.InputSystem;

namespace HexFall.Player.Locomotion
{
    // Receives Move, Look, Jump, Sprint and Crouch from PlayerInput (Send Messages) and exposes them as plain
    // values. IsMouseLook is true while the active control scheme is KeyboardMouse, which is how the
    // look delta is told apart (a mouse delta is per frame, a stick value is a rate). Also locks the
    // cursor while the game has focus.
    [RequireComponent(typeof(PlayerInput))]
    public sealed class PlayerInputReader : MonoBehaviour
    {
        private const string KeyboardMouseScheme = "KeyboardMouse";

        [SerializeField] private bool lockCursor = true;

        private PlayerInput _playerInput;
        private bool _jumpPressed;
        private bool _crouchPressed;

        public Vector2 Move { get; private set; }
        public Vector2 Look { get; private set; }
        public bool Sprint { get; private set; }

        public bool IsMouseLook => _playerInput != null && _playerInput.currentControlScheme == KeyboardMouseScheme;

        private void Awake()
        {
            _playerInput = GetComponent<PlayerInput>();
        }

        private void OnEnable()
        {
            ApplyCursorLock(lockCursor);
        }

        // Release the cursor when the reader goes away (menus, pause, scene unload).
        private void OnDisable()
        {
            ApplyCursorLock(false);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            ApplyCursorLock(hasFocus && lockCursor);
        }

        public void OnMove(InputValue value) => Move = value.Get<Vector2>();

        public void OnLook(InputValue value) => Look = value.Get<Vector2>();

        public void OnJump(InputValue value)
        {
            if (value.isPressed) _jumpPressed = true;
        }

        public void OnSprint(InputValue value) => Sprint = value.isPressed;

        public void OnCrouch(InputValue value)
        {
            if (value.isPressed) _crouchPressed = true;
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

        private void ApplyCursorLock(bool locked)
        {
            if (!ControlsCursor) return;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}

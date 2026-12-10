using UnityEngine;

namespace HexFall.Player.Server
{
    // The span after a respawn during which the player rises from the respawn circle: no control and no damage.
    // Pure and clock-free (every call takes the server time). Unlike RespawnSchedule, starting again replaces the
    // window: a finished one stays "active" until cleared, so the next respawn must be able to open a new one.
    public sealed class RespawnRiseWindow
    {
        // The circle grows for 0.5 s (RespawnCircleVfx default) and the player then needs about a second to go
        // from crouched to standing, so the window ends right after the rise animation.
        public const float DefaultSeconds = 1.5f;

        private bool _active;
        private float _startedAt;
        private float _duration;

        // True once a window with a positive duration was started and not cleared.
        public bool IsActive => _active;

        // A non-positive duration starts no window.
        public void Start(float now, float durationSeconds)
        {
            _active = durationSeconds > 0f;
            _startedAt = now;
            _duration = durationSeconds;
        }

        public bool IsRising(float now) => _active && now < _startedAt + _duration;

        public bool IsDone(float now) => _active && now >= _startedAt + _duration;

        // 0 at the start (and before it or when not started), 1 once the window is over.
        public float Progress(float now) => _active ? Mathf.Clamp01((now - _startedAt) / _duration) : 0f;

        public void Clear() => _active = false;
    }
}

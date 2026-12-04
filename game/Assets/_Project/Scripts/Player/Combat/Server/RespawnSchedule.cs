using UnityEngine;

namespace HexFall.Player.Server
{
    // When a dead player comes back: started at the moment of death, due after a delay. Pure and clock-free
    // (every call takes the server time). Starting again while a respawn is already pending changes nothing, so
    // a second hit on a corpse cannot postpone it.
    public sealed class RespawnSchedule
    {
        private bool _pending;
        private float _dueAt;

        public bool IsPending => _pending;

        public void Start(float now, float delaySeconds)
        {
            if (_pending) return;
            _pending = true;
            _dueAt = now + Mathf.Max(0f, delaySeconds);
        }

        public bool IsDue(float now) => _pending && now >= _dueAt;

        // Seconds left, 0 when due or not started.
        public float Remaining(float now) => _pending ? Mathf.Max(0f, _dueAt - now) : 0f;

        public void Clear() => _pending = false;
    }
}

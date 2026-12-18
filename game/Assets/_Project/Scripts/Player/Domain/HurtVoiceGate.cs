namespace HexFall.Player
{
    // Decides when the wizard grunts. A damaging hit grunts only when no damaging hit arrived during
    // the last quietSeconds; every damaging hit restarts that window (a quiet window, not a cooldown),
    // so a beam or a volley grunts once at its start and the voice re-arms after a pause. The clips
    // alternate so the same one never plays twice in a row. Hits that dealt nothing are ignored.
    public sealed class HurtVoiceGate
    {
        private readonly float _quietSeconds;
        private readonly int _clipCount;
        private bool _hasHit;
        private float _lastHit;
        private int _next;

        public HurtVoiceGate(float quietSeconds, int clipCount)
        {
            _quietSeconds = float.IsNaN(quietSeconds) || quietSeconds < 0f ? 0f : quietSeconds;
            _clipCount = clipCount < 0 ? 0 : clipCount;
        }

        // Returns the index of the clip to play, or -1 for silence.
        public int OnHit(int taken, float now)
        {
            if (taken <= 0) return -1;

            var quiet = !_hasHit || now - _lastHit >= _quietSeconds;
            _hasHit = true;
            _lastHit = now;
            if (!quiet || _clipCount == 0) return -1;

            var index = _next;
            _next = (_next + 1) % _clipCount;
            return index;
        }
    }
}

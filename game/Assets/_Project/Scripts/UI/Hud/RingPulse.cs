using UnityEngine;

namespace HexFall.UI
{
    // The scale bounce of a HUD ring (portrait on a hit, spell ring on a spell change). Pure on purpose: the caller owns the clock.
    public sealed class RingPulse
    {
        public const float DefaultDuration = 0.4f;
        public const float DefaultPeakGrowth = 0.04f;

        // Just under 1 so float rounding at the very end of the duration still reads as settled.
        private const float SettledAt = 0.9999f;

        private readonly float _duration;
        private readonly float _peakGrowth;
        private float _start = float.NegativeInfinity;

        public RingPulse(float duration = DefaultDuration, float peakGrowth = DefaultPeakGrowth)
        {
            _duration = duration;
            _peakGrowth = peakGrowth;
        }

        // Starts (or restarts) the pulse. A non-finite time is ignored.
        public void Trigger(float now)
        {
            if (float.IsFinite(now)) _start = now;
        }

        public void Reset() => _start = float.NegativeInfinity;

        public bool IsActive(float now) => Progress(now, out _);

        // One half-sine bounce: the multiplier of the resting scale rises to the peak mid-way and is exactly 1
        // again when the duration is over.
        public float Sample(float now)
        {
            if (!Progress(now, out var t)) return 1f;
            return 1f + _peakGrowth * Mathf.Sin(Mathf.PI * t);
        }

        private bool Progress(float now, out float t)
        {
            t = 0f;
            if (!float.IsFinite(now) || !(_duration > 0f)) return false;
            t = (now - _start) / _duration;
            return t >= 0f && t < SettledAt;
        }
    }
}

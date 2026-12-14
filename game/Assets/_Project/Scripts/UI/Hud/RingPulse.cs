using UnityEngine;

namespace HexFall.UI
{
    // What the portrait ring shows at one instant: Scale multiplies its resting scale (1 = rest) and Flash is how
    // far the highlight brightens toward full opacity (0 = resting look).
    public readonly struct RingPulseSample
    {
        public RingPulseSample(float scale, float flash)
        {
            Scale = scale;
            Flash = flash;
        }

        public float Scale { get; }
        public float Flash { get; }
    }

    // The portrait ring's bounce on a hit. Pure on purpose: the caller owns the clock.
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

        // One half-sine bounce: scale and flash rise together to the peak mid-way and are exactly 1 and 0 again
        // when the duration is over.
        public RingPulseSample Sample(float now)
        {
            if (!Progress(now, out var t)) return new RingPulseSample(1f, 0f);
            var arc = Mathf.Sin(Mathf.PI * t);
            return new RingPulseSample(1f + _peakGrowth * arc, arc);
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

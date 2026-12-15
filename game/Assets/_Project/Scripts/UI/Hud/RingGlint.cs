using UnityEngine;

namespace HexFall.UI
{
    // What the spell ring's highlight layer shows at one instant: Flash is how far it brightens toward full
    // opacity (0 = resting look), RotationDegrees how far the glint has travelled round the ring (0 = rest).
    public readonly struct RingGlintSample
    {
        public RingGlintSample(float flash, float rotationDegrees)
        {
            Flash = flash;
            RotationDegrees = rotationDegrees;
        }

        public float Flash { get; }
        public float RotationDegrees { get; }
    }

    // The glint across the spell ring when the active spell changes. Pure on purpose: the caller owns the clock.
    public sealed class RingGlint
    {
        public const float DefaultDuration = 0.45f;

        // Just under 1 so float rounding at the very end of the duration still reads as settled.
        private const float SettledAt = 0.9999f;

        private readonly float _duration;
        private float _start = float.NegativeInfinity;

        public RingGlint(float duration = DefaultDuration)
        {
            _duration = duration;
        }

        // Starts (or restarts) the glint. A non-finite time is ignored.
        public void Trigger(float now)
        {
            if (float.IsFinite(now)) _start = now;
        }

        public void Reset() => _start = float.NegativeInfinity;

        public bool IsActive(float now) => Progress(now, out _);

        // Flash swells and fades in one arc; the glint makes one full turn that slows toward the end, so both
        // land exactly on the resting values (0, 0) when the duration is over.
        public RingGlintSample Sample(float now)
        {
            if (!Progress(now, out var t)) return new RingGlintSample(0f, 0f);
            var remaining = 1f - t;
            return new RingGlintSample(Mathf.Sin(Mathf.PI * t), 360f * remaining * remaining);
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

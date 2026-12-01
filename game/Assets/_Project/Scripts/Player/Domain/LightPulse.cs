using System;

namespace HexFall.Player
{
    // The slow pulse of a water light as a pure function of time: a multiplier around 1, never outside
    // [1 - depth, 1 + depth]. Two sines (about 0.33 Hz and 0.13 Hz, so a swell every few seconds) make it gentle and
    // never repeating exactly; the seed shifts the phases so neighbouring orbs do not pulse together. Unlike
    // LightFlicker there is nothing quick or jumpy in it. An unusable time, seed or depth gives the neutral 1.
    public static class LightPulse
    {
        public const float MaxDepth = 0.9f;

        public static float Factor(float time, float seed, float depth)
        {
            if (!IsFinite(time) || !IsFinite(seed) || !IsFinite(depth) || depth <= 0f) return 1f;
            depth = Math.Min(depth, MaxDepth);

            double t = time;
            double wave = 0.7 * Math.Sin(2.0 * Math.PI * 0.33 * t + seed)
                        + 0.3 * Math.Sin(2.0 * Math.PI * 0.13 * t + 1.7 * seed + 1.0);
            return 1f + depth * (float)wave;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}

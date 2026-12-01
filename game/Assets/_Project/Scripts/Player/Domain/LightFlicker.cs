using System;

namespace HexFall.Player
{
    // The flicker of a flame's light as a pure function of time: a multiplier around 1, never outside
    // [1 - depth, 1 + depth]. Three incommensurate sines (about 1.3, 2.1 and 3.8 Hz) make it irregular without ever
    // jumping, and the seed shifts their phases so two flames next to each other do not pulse together.
    // An unusable time, seed or depth gives the neutral 1.
    public static class LightFlicker
    {
        public const float MaxDepth = 0.9f;

        public static float Factor(float time, float seed, float depth)
        {
            if (!IsFinite(time) || !IsFinite(seed) || !IsFinite(depth) || depth <= 0f) return 1f;
            depth = Math.Min(depth, MaxDepth);

            double t = time;
            double wave = 0.5 * Math.Sin(8.0 * t + seed)
                        + 0.3 * Math.Sin(13.3 * t + 2.1 * seed + 1.3)
                        + 0.2 * Math.Sin(23.7 * t + 0.7 * seed + 2.9);
            return 1f + depth * (float)wave;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}

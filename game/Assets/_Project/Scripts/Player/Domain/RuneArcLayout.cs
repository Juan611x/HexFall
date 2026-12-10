using System.Collections.Generic;
using UnityEngine;

namespace HexFall.Player
{
    // Where the small runes sit along the indicator arc and how big each one is.
    public static class RuneArcLayout
    {
        public readonly struct Rune
        {
            // Degrees from the tip along the arc; negative to one side, positive to the other.
            public readonly float AngleOffset;
            // 1 at the tip, shrinking toward the ends: (1 - distance / halfSpan) ^ 1.6, in [0, 1].
            public readonly float Size;

            public Rune(float angleOffset, float size)
            {
                AngleOffset = angleOffset;
                Size = size;
            }
        }

        private const float Growth = 1.6f;

        // How much of the arc shows at an angle from the tip: 1 up to fadeStart degrees, then a smooth fall to 0 at
        // the half span (the same curve the arc shader uses, so runes fade with the line they sit on).
        public static float EdgeFade(float offsetDegrees, float halfSpanDegrees, float fadeStartDegrees)
        {
            var t = Mathf.Clamp01((Mathf.Abs(offsetDegrees) - fadeStartDegrees) / Mathf.Max(halfSpanDegrees - fadeStartDegrees, 1e-3f));
            return 1f - t * t * (3f - 2f * t);
        }

        // `count` evenly spaced slots across the whole span (-halfSpan..+halfSpan), without those closer to the tip
        // than tipGap (a share of the half span). The result is symmetric around the tip; the left half comes first.
        public static List<Rune> Build(float halfSpanDegrees, float tipGap, int count)
        {
            var runes = new List<Rune>();
            if (count <= 0 || float.IsNaN(halfSpanDegrees) || halfSpanDegrees <= 0f) return runes;
            var gap = float.IsNaN(tipGap) ? 0f : Mathf.Clamp01(tipGap);

            for (var i = 0; i < count; i++)
            {
                var along = (i + 0.5f) / count * 2f - 1f; // -1..1
                var off = Mathf.Abs(along);
                if (off < gap) continue;
                runes.Add(new Rune(along * halfSpanDegrees, Mathf.Pow(1f - off, Growth)));
            }
            return runes;
        }
    }
}

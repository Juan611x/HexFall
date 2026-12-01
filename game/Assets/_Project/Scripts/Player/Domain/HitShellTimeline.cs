using System;
using System.Collections.Generic;

namespace HexFall.Player
{
    // The clock of one hit shell: it spreads out from the hit point (smooth 0 to 1), holds, then fades from
    // 1 to 0. An elapsed time that is negative or NaN means the hit has not started. Also picks which pool
    // slot a new hit takes.
    public readonly struct HitShellTimeline
    {
        private readonly float _spread;
        private readonly float _hold;
        private readonly float _fade;

        public HitShellTimeline(float spreadSeconds, float holdSeconds, float fadeSeconds)
        {
            _spread = Check(spreadSeconds, nameof(spreadSeconds));
            _hold = Check(holdSeconds, nameof(holdSeconds));
            _fade = Check(fadeSeconds, nameof(fadeSeconds));
        }

        public float TotalSeconds => _spread + _hold + _fade;

        public float Progress(float elapsed)
        {
            if (!Started(elapsed)) return 0f;
            if (elapsed >= _spread) return 1f;
            var x = elapsed / _spread;
            return x * x * (3f - 2f * x);
        }

        public float Fade(float elapsed)
        {
            if (!Started(elapsed)) return 0f;
            var intoFade = elapsed - _spread - _hold;
            if (intoFade >= _fade) return 0f;
            if (intoFade <= 0f) return 1f;
            return 1f - intoFade / _fade;
        }

        public bool IsDone(float elapsed) => Started(elapsed) && elapsed >= TotalSeconds;

        // The first slot that is not busy; when all are busy, the one started longest ago (smallest start
        // time). -1 when there are no slots.
        public static int PickSlot(IReadOnlyList<bool> busy, IReadOnlyList<float> startedAt)
        {
            var oldest = -1;
            for (var i = 0; i < busy.Count; i++)
            {
                if (!busy[i]) return i;
                if (oldest < 0 || startedAt[i] < startedAt[oldest]) oldest = i;
            }
            return oldest;
        }

        private static bool Started(float elapsed) => !float.IsNaN(elapsed) && elapsed >= 0f;

        private static float Check(float value, string name)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
                throw new ArgumentOutOfRangeException(name, value, "must be a finite, non-negative duration");
            return value;
        }
    }
}

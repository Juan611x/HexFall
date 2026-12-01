using UnityEngine;

namespace HexFall.Player
{
    // The time curve of a surface mark: fully visible while held, then a linear fade to nothing.
    public static class MarkFade
    {
        public static float Alpha(float elapsed, float hold, float fade)
        {
            if (elapsed < hold) return 1f;
            if (fade <= 0f) return 0f;
            return Mathf.Clamp01(1f - (elapsed - hold) / fade);
        }

        public static bool IsDone(float elapsed, float hold, float fade) => elapsed >= hold + Mathf.Max(0f, fade);
    }
}

using UnityEngine;

namespace HexFall.UI
{
    // The pure timing of the tutorial card's loop animations, taken from the mockup's CSS keyframes. Every function maps
    // a clock time to a 0..1 amount (or a pixel lift) so the card can drive keycaps, mouse glyphs and pickups from one clock.
    public static class TutorialCardMotion
    {
        // The default loop of a keycap or mouse glyph; the inline crouch key loops faster (--t: 1.6s in the mockup).
        public const float KeyPeriod = 2.4f;
        public const float InlineKeyPeriod = 1.6f;

        // A pickup bobs 6 px up over 1.8 s with ease-in-out.
        public const float BobPeriod = 1.8f;
        public const float BobHeight = 6f;

        // Keyframes as fractions of the loop: down at 6%, up again from 18% to 24% (a click or key press).
        private const float PressDown = 0.06f;
        private const float PressHold = 0.18f;
        private const float PressUp = 0.24f;

        // A held mouse button: lit from 6% to 62%, released by 68%.
        private const float HoldDown = 0.06f;
        private const float HoldEnd = 0.62f;
        private const float HoldUp = 0.68f;

        // How far a key is pressed, 0 (up) to 1 (down). Before the delay has passed it rests, like a CSS animation
        // with a positive delay and no fill mode.
        public static float KeyPress(float t, float period, float delay)
        {
            var phase = Phase(t, period, delay);
            return phase < 0f ? 0f : Trapezoid(phase, PressDown, PressHold, PressUp);
        }

        // A mouse click flashes its button on the same keyframes as a key press.
        public static float MouseFlash(float t, float period, float delay) => KeyPress(t, period, delay);

        // A held button lights up quickly and stays lit for most of the loop.
        public static float MouseHold(float t, float period, float delay)
        {
            var phase = Phase(t, period, delay);
            return phase < 0f ? 0f : Trapezoid(phase, HoldDown, HoldEnd, HoldUp);
        }

        // How many pixels a pickup is lifted at time t (0 at rest, BobHeight at the top), eased at both ends of each half.
        public static float Bob(float t)
        {
            if (float.IsNaN(t) || float.IsInfinity(t)) return 0f;
            var cycle = t / BobPeriod;
            var phase = cycle - Mathf.Floor(cycle);
            var half = phase < 0.5f ? phase * 2f : 2f - phase * 2f;
            return BobHeight * half * half * (3f - 2f * half);
        }

        // Position in the loop (0..1), or -1 while the animation has not started or its inputs are unusable.
        private static float Phase(float t, float period, float delay)
        {
            if (!(period > 0f) || float.IsNaN(t) || float.IsNaN(delay) || float.IsInfinity(t)) return -1f;
            var elapsed = t - delay;
            if (elapsed < 0f) return -1f;
            var cycle = elapsed / period;
            return cycle - Mathf.Floor(cycle);
        }

        // 0 -> 1 up to down, 1 until hold, 1 -> 0 until up, then 0.
        private static float Trapezoid(float phase, float down, float hold, float up)
        {
            if (phase < down) return phase / down;
            if (phase <= hold) return 1f;
            if (phase < up) return 1f - (phase - hold) / (up - hold);
            return 0f;
        }
    }
}

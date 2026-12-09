using System;

namespace HexFall.Player
{
    // Decides how much of a texel belongs to the wizard's blue suit (0 = not suit, 255 = suit).
    // Used by the editor tool that generates the suit mask from the original texture.
    public static class SuitMaskClassifier
    {
        private const float HueMin = 185f;
        private const float HueMax = 270f;
        private const float MinValue = 0.08f;

        // The suit's stitches and shadows are faded, almost grey blues; the hair is a light grey with a faint
        // blue cast. Dark texels therefore need less saturation to count as suit than light ones.
        private const float DarkValueLimit = 0.5f;
        private const float DarkEdgeStart = 0.06f;
        private const float DarkEdgeEnd = 0.16f;
        private const float LightEdgeStart = 0.12f;
        private const float LightEdgeEnd = 0.30f;

        public static byte Mask(byte r, byte g, byte b)
        {
            var max = Math.Max(r, Math.Max(g, b)) / 255f;
            var min = Math.Min(r, Math.Min(g, b)) / 255f;
            if (max < MinValue) return 0;

            var chroma = max - min;
            if (chroma <= 0f) return 0;

            var hue = Hue(r / 255f, g / 255f, b / 255f, max, chroma);
            if (hue < HueMin || hue > HueMax) return 0;

            var saturation = chroma / max;
            var dark = max < DarkValueLimit;
            var start = dark ? DarkEdgeStart : LightEdgeStart;
            var end = dark ? DarkEdgeEnd : LightEdgeEnd;
            var t = Math.Max(0f, Math.Min((saturation - start) / (end - start), 1f));
            var smooth = t * t * (3f - 2f * t);
            return (byte)Math.Round(smooth * 255f);
        }

        // Hue in degrees, 0-360. Chroma is greater than zero here.
        private static float Hue(float r, float g, float b, float max, float chroma)
        {
            float h;
            if (max == r) h = ((g - b) / chroma) % 6f;
            else if (max == g) h = (b - r) / chroma + 2f;
            else h = (r - g) / chroma + 4f;
            h *= 60f;
            return h < 0f ? h + 360f : h;
        }
    }
}

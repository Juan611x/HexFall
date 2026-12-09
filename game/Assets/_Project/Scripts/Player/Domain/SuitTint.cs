using UnityEngine;

namespace HexFall.Player
{
    // The suit recolor math of the PSXLit shader, in C# so it can be tested. Keep both in sync: the shader
    // (Rendering/Shaders/PSXLit.shader, "suit recolor") mirrors Recolor.
    public static class SuitTint
    {
        // Linear luminance of the original suit color (32, 43, 76); the match color is the average tint.
        public const float ReferenceLuminance = 0.0254f;

        // Scales the match color by how bright the texel is. Bright texels of a bright color would exceed 1 and clip
        // towards white, so the result is normalised by its largest channel when it overshoots: brightness saturates
        // but the hue stays that of the color.
        public static Color Recolor(float luminance, Color suitColorLinear)
        {
            var ratio = luminance / ReferenceLuminance;
            var r = suitColorLinear.r * ratio;
            var g = suitColorLinear.g * ratio;
            var b = suitColorLinear.b * ratio;
            var max = Mathf.Max(r, Mathf.Max(g, b));
            if (max > 1f)
            {
                r /= max;
                g /= max;
                b /= max;
            }

            return new Color(r, g, b, 1f);
        }
    }
}

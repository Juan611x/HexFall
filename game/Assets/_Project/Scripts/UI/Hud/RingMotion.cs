using UnityEngine;
using UIE = UnityEngine.UIElements;

namespace HexFall.UI
{
    // The resting looks (from Hud.uss) the ring motion animates around; a test keeps these in step with the USS.
    internal static class RingMotion
    {
        public const float PortraitRestScale = 1.265f;
        public const float HighlightRestOpacity = 0.8f;

        // Highlight opacity at a flash level: the USS resting opacity at 0, fully opaque at 1.
        public static float Flashed(float flash) => Mathf.Lerp(HighlightRestOpacity, 1f, Mathf.Clamp01(flash));

        // The spell ring's glint on its highlight layer: brightens and turns about the layer centre (its default
        // transform-origin). At rest (0, 0) the inline styles are cleared so the USS values apply exactly.
        public static void ApplyGlint(UIE.VisualElement highlight, RingGlintSample sample)
        {
            if (highlight == null) return;
            var resting = sample.Flash == 0f && sample.RotationDegrees == 0f;
            highlight.style.opacity = resting ? UIE.StyleKeyword.Null : Flashed(sample.Flash);
            highlight.style.rotate = resting
                ? UIE.StyleKeyword.Null
                : new UIE.StyleRotate(new UIE.Rotate(new UIE.Angle(sample.RotationDegrees, UIE.AngleUnit.Degree)));
        }
    }
}

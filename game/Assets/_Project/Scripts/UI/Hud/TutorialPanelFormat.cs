using UnityEngine;

namespace HexFall.UI
{
    // The pure numbers and text of the tutorial panel.
    public static class TutorialPanelFormat
    {
        // Progress clamped to 0..1; NaN counts as 0.
        public static float Progress(float progress01) =>
            float.IsNaN(progress01) ? 0f : Mathf.Clamp01(progress01);

        // Width of the bar fill, as a percent of the bar.
        public static float FillPercent(float progress01) => Progress(progress01) * 100f;

        public static string Message(string message) => message == null ? "" : message.Trim();
    }
}

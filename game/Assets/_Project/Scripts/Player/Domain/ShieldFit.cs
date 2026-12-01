using UnityEngine;

namespace HexFall.Player
{
    // Where the parry shield sits on a body whose capsule changes height (crouch, slide, climb). The shield is
    // authored around the standing body; the fit keeps it around the capsule: its local y follows the capsule center
    // and its scale follows the height ratio. The ratio never grows past standing and is floored at MinRatio, so a
    // crouched body is still covered (1.1 / 1.8 = 0.61 sits just above the floor, a deeper squash stays readable).
    // Non-finite or non-positive inputs fall back to the authored values.
    public static class ShieldFit
    {
        public const float MinRatio = 0.6f;

        public static (float localY, float scale) For(
            float centerY, float height, float standCenterY, float standHeight, float authoredY, float authoredScale)
        {
            if (!IsFinite(centerY) || !IsFinite(height) || !IsFinite(standCenterY) || !IsFinite(standHeight)
                || !IsFinite(authoredY) || !IsFinite(authoredScale) || height <= 0f || standHeight <= 0f)
                return (authoredY, authoredScale);

            float ratio = Mathf.Clamp(height / standHeight, MinRatio, 1f);
            return (authoredY + (centerY - standCenterY), authoredScale * ratio);
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}

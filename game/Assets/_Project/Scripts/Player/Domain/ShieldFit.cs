using UnityEngine;

namespace HexFall.Player
{
    // Where the parry shield sits on a body whose capsule changes height (crouch, slide, climb). The shield is
    // authored around the standing body; the fit keeps it on the body: its local y follows the capsule center.
    // Its size never changes: a crouched or sliding wizard keeps the full-size shield, even if it dips into the floor.
    // Non-finite or non-positive inputs fall back to the authored values.
    public static class ShieldFit
    {
        public static (float localY, float scale) For(
            float centerY, float height, float standCenterY, float standHeight, float authoredY, float authoredScale)
        {
            if (!IsFinite(centerY) || !IsFinite(height) || !IsFinite(standCenterY) || !IsFinite(standHeight)
                || !IsFinite(authoredY) || !IsFinite(authoredScale) || height <= 0f || standHeight <= 0f)
                return (authoredY, authoredScale);

            return (authoredY + (centerY - standCenterY), authoredScale);
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}

using UnityEngine;

namespace HexFall.Player
{
    // Pure maths for the directional damage indicator: where a hit came from, seen from the screen.
    public static class DamageDirection
    {
        // Degrees clockwise from screen-up in [0, 360): 0 = straight ahead of the viewer, 90 = right, 180 = behind,
        // 270 = left. Only the ground plane counts (height and camera pitch are ignored). A hit from the viewer's own
        // spot has no direction and reads 0; a viewer looking straight up or down is taken to face +Z.
        public static float ScreenAngle(Vector3 origin, Vector3 viewerPosition, Vector3 viewerForward)
        {
            var dx = origin.x - viewerPosition.x;
            var dz = origin.z - viewerPosition.z;
            if (dx * dx + dz * dz < 1e-8f) return 0f;

            var fx = viewerForward.x;
            var fz = viewerForward.z;
            if (fx * fx + fz * fz < 1e-8f) { fx = 0f; fz = 1f; }

            var degrees = Mathf.Atan2(dx * fz - dz * fx, dx * fx + dz * fz) * Mathf.Rad2Deg;
            return degrees < 0f ? degrees + 360f : degrees;
        }
    }
}

using UnityEngine;

namespace HexFall.Player.Locomotion
{
    // Camera look maths: turns a look delta into yaw and pitch in degrees. Yaw wraps into [0, 360)
    // and pitch is clamped to the given limits.
    public static class LookAngles
    {
        private const float DeadSqrMagnitude = 0.0001f;

        // The delta and multiplier to hand to Apply for one device. The mouse settings leave the stick alone. The
        // sensitivity goes into the multiplier, not the delta, so a low one does not widen Apply's dead zone.
        public static (Vector2 delta, float multiplier) Tune(Vector2 lookDelta, bool isMouse, float deltaTime,
            float gamepadSensitivity, float mouseSensitivity, bool invertY)
        {
            if (!isMouse) return (lookDelta, deltaTime * gamepadSensitivity);
            if (invertY) lookDelta.y = -lookDelta.y;
            return (lookDelta, mouseSensitivity);
        }

        // multiplier is the sensitivity for a mouse (the delta is already per frame) and includes deltaTime for a stick.
        // A positive vertical delta looks up, which lowers the pitch.
        public static (float yaw, float pitch) Apply(float yaw, float pitch, Vector2 lookDelta, float multiplier, float bottomClamp, float topClamp)
        {
            if (lookDelta.sqrMagnitude >= DeadSqrMagnitude)
            {
                yaw += lookDelta.x * multiplier;
                pitch -= lookDelta.y * multiplier;
            }
            return (Mathf.Repeat(yaw, 360f), Mathf.Clamp(pitch, bottomClamp, topClamp));
        }
    }
}

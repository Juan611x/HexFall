using UnityEngine;

namespace HexFall.Player
{
    // Pure maths for the camera shake a hit causes.
    public static class DamageShake
    {
        // Impulse amplitude for a hit: nothing for no damage (or no max health to compare with), otherwise a
        // line from minAmplitude (a scratch) to maxAmplitude (the whole health or more) over the share of max
        // health taken. Odd limits (NaN, infinite, negative, max below min) are made safe rather than thrown.
        public static float Amplitude(int taken, int maxHealth, float minAmplitude, float maxAmplitude)
        {
            if (taken <= 0 || maxHealth <= 0) return 0f;
            var min = Sane(minAmplitude);
            var max = Mathf.Max(min, Sane(maxAmplitude));
            var share = Mathf.Clamp01(taken / (float)maxHealth);
            return min + (max - min) * share;
        }

        // The push on the camera: away from where the hit came from, as strong as the amplitude. A hit from
        // the camera's own spot has no direction, so it pushes straight down.
        public static Vector3 Velocity(Vector3 origin, Vector3 cameraPosition, float amplitude)
        {
            var away = cameraPosition - origin;
            if (away.sqrMagnitude < 1e-8f) return Vector3.down * amplitude;
            return away.normalized * amplitude;
        }

        private static float Sane(float value) => float.IsNaN(value) || float.IsInfinity(value) || value < 0f ? 0f : value;
    }
}

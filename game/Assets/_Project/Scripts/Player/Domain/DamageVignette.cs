using UnityEngine;

namespace HexFall.Player
{
    // The ink vignette the local player sees when hit: how much ink creeps in from the screen edges and from
    // which side. A hit raises it at once (on top of the ink still showing, clamped at 1) and the ink eases out
    // over the lifetime, (1 - t)^2 like the indicator marks. The angle is the one of the latest hit, in the
    // DamageDirection.ScreenAngle convention (degrees clockwise from screen-up), and stays while the ink fades.
    public sealed class DamageVignette
    {
        private readonly float _lifetime;
        private float _peak;
        private float _age;

        public DamageVignette(float lifetimeSeconds)
        {
            _lifetime = float.IsNaN(lifetimeSeconds) || lifetimeSeconds < 0.01f ? 0.01f : lifetimeSeconds;
        }

        // How far the ink reaches right now, 0 (nothing) to 1 (full).
        public float Intensity
        {
            get
            {
                if (_peak <= 0f) return 0f;
                var left = 1f - Mathf.Clamp01(_age / _lifetime);
                return _peak * left * left;
            }
        }

        public bool Active => Intensity > 0f;

        // Screen angle of the latest hit, degrees clockwise from screen-up.
        public float Angle { get; private set; }

        // How strongly a hit reads: nothing for no damage (or no max health to compare with), otherwise a line from
        // minStrength (a scratch) to maxStrength (the whole health or more) over the share of max health taken.
        public static float StrengthOf(int taken, int maxHealth, float minStrength = 0.35f, float maxStrength = 1f)
        {
            if (taken <= 0 || maxHealth <= 0) return 0f;
            var min = float.IsNaN(minStrength) ? 0f : Mathf.Clamp01(minStrength);
            var max = float.IsNaN(maxStrength) ? 1f : Mathf.Clamp01(maxStrength);
            max = Mathf.Max(min, max);
            return min + (max - min) * Mathf.Clamp01(taken / (float)maxHealth);
        }

        public void Add(float strength, float angleDegrees)
        {
            if (float.IsNaN(strength) || strength <= 0f) return;
            _peak = Mathf.Min(1f, Intensity + strength);
            _age = 0f;
            if (!float.IsNaN(angleDegrees)) Angle = angleDegrees;
        }

        public void Step(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || deltaTime <= 0f || _peak <= 0f) return;
            _age += deltaTime;
            if (_age >= _lifetime) _peak = 0f;
        }

        public void Clear() => _peak = 0f;
    }
}

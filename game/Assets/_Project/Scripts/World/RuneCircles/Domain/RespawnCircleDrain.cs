using UnityEngine;

namespace HexFall.World.RuneCircles
{
    // How long the last particles of a closed respawn circle need to fade out: the longest lifetime a system can
    // produce (whatever curve mode it uses) divided by its simulation speed. Pure math over Unity value types.
    public static class RespawnCircleDrain
    {
        private const int CurveSamples = 32;

        public static float MaxLifetime(ParticleSystem.MinMaxCurve lifetime)
        {
            switch (lifetime.mode)
            {
                case ParticleSystemCurveMode.Constant:
                    return lifetime.constant;
                case ParticleSystemCurveMode.TwoConstants:
                    return Mathf.Max(lifetime.constantMin, lifetime.constantMax);
                case ParticleSystemCurveMode.Curve:
                    return Peak(lifetime.curve) * lifetime.curveMultiplier;
                case ParticleSystemCurveMode.TwoCurves:
                    return Mathf.Max(Peak(lifetime.curveMin), Peak(lifetime.curveMax)) * lifetime.curveMultiplier;
                default:
                    return lifetime.constantMax;
            }
        }

        // Seconds of wall-clock time the particles still need; a non-positive speed is treated as normal speed.
        public static float Delay(float maxLifetime, float simulationSpeed)
        {
            if (maxLifetime <= 0f) return 0f;
            return simulationSpeed > 0f ? maxLifetime / simulationSpeed : maxLifetime;
        }

        private static float Peak(AnimationCurve curve)
        {
            if (curve == null || curve.length == 0) return 0f;
            var peak = float.MinValue;
            foreach (var key in curve.keys) peak = Mathf.Max(peak, key.value);
            var start = curve.keys[0].time;
            var span = curve.keys[curve.length - 1].time - start;
            for (var i = 0; i <= CurveSamples; i++) peak = Mathf.Max(peak, curve.Evaluate(start + span * i / CurveSamples));
            return peak;
        }
    }
}

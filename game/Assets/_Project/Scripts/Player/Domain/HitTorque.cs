using UnityEngine;

namespace HexFall.Player
{
    // Pure maths for how a hit twists the upper body: the torque of the hit about the point the torso bends
    // around. All vectors in the same space (body space in practice: x right, y up, z forward); the result is
    // an angular impulse in degrees per second with Unity Euler signs (+x tips the top forward, +y turns the
    // right shoulder back), ready for HitRecoil.Kick.
    public static class HitTorque
    {
        // The way the hit travels: from its source to the point it struck, or against the struck surface's
        // normal when there is no source (or the source sits on the point). Zero when neither says anything.
        public static Vector3 Direction(Vector3 point, Vector3 normal, Vector3? source)
        {
            if (source.HasValue)
            {
                var travel = point - source.Value;
                if (IsUsable(travel)) return travel.normalized;
            }
            return IsUsable(normal) ? -normal.normalized : Vector3.zero;
        }

        // (point - pivot) x direction, scaled by the damage taken and the gain, clamped to maxImpulse. The pivot
        // must sit where the torso bends (lower spine), below the chest: a hit level with the pivot has no lever
        // to tip the torso. Nothing taken, a missing direction or non-finite input gives no kick.
        public static Vector3 Impulse(Vector3 point, Vector3 pivot, Vector3 direction, int taken, float gain, float maxImpulse)
        {
            if (taken <= 0 || !IsFinite(point) || !IsFinite(pivot) || !IsUsable(direction)) return Vector3.zero;
            var scale = taken * Sane(gain);
            var limit = Sane(maxImpulse);
            if (scale <= 0f || limit <= 0f) return Vector3.zero;

            var torque = Vector3.Cross(point - pivot, direction.normalized) * scale;
            return IsFinite(torque) ? Vector3.ClampMagnitude(torque, limit) : Vector3.zero;
        }

        private static bool IsUsable(Vector3 v) => IsFinite(v) && v.sqrMagnitude > 1e-8f;

        private static bool IsFinite(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static float Sane(float value) => IsFinite(value) && value > 0f ? value : 0f;
    }
}

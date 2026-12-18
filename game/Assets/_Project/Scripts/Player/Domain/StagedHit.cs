using UnityEngine;

namespace HexFall.Player
{
    // A projectile hit staged on the wizard when there is no real shot (the tutorial's unblockable damage): it comes
    // from a distance ahead and to the right, chest high, and lands on the chest. Origin is where it was fired from,
    // Point where it struck and Normal the struck surface, facing the shooter.
    public readonly struct StagedHit
    {
        public const float ChestHeight = 1.3f;
        public const float Distance = 8f;
        public const float BodyRadius = 0.25f;

        public readonly Vector3 Origin;
        public readonly Vector3 Point;
        public readonly Vector3 Normal;

        private StagedHit(Vector3 origin, Vector3 point, Vector3 normal)
        {
            Origin = origin;
            Point = point;
            Normal = normal;
        }

        public static StagedHit Of(Vector3 feet, Vector3 forward, Vector3 right)
        {
            var chest = feet + Vector3.up * ChestHeight;
            var toShooter = Flat(forward) + Flat(right) * 0.6f;
            toShooter = toShooter.sqrMagnitude > 1e-6f ? toShooter.normalized : Vector3.forward;
            return new StagedHit(chest + toShooter * Distance, chest + toShooter * BodyRadius, toShooter);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}

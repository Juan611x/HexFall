using UnityEngine;

namespace HexFall.Player
{
    // The sphere sweep a projectile makes along one step of its flight: the nearest collider that is not the
    // owner's. Shared by the offline Bolt and the server's simulation, so both agree on what a shot hits.
    public static class ProjectileSweep
    {
        // True when the segment from `from` along `direction` (unit) for `distance` meets a collider that does
        // not belong to the owner. The point and normal of a sweep that starts inside a collider are the start
        // and the reverse of the direction (the physics query reports nothing useful then).
        public static bool TryNearest(GameObject owner, Vector3 from, Vector3 direction, float distance, float radius, out RaycastHit nearest)
        {
            nearest = default;
            var found = false;
            foreach (var hit in Physics.SphereCastAll(from, radius, direction, distance, CollisionLayers.SpellHitMask, QueryTriggerInteraction.Ignore))
            {
                if (OwnerFilter.Owns(owner, hit.collider.transform)) continue;
                if (found && hit.distance >= nearest.distance) continue;
                nearest = hit;
                found = true;
            }
            if (!found) return false;
            if (nearest.distance <= 0f)
            {
                nearest.point = from;
                nearest.normal = -direction;
            }
            return true;
        }
    }
}

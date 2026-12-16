using HexFall.Player.Spells;
using UnityEngine;

namespace HexFall.Player
{
    // The physics query of a channelled beam: a ray from the muzzle along the aim, up to the range, stopped by
    // the first collider that is not the owner's. Shared by SpellBeam (offline and cosmetic) and the server.
    public static class BeamCast
    {
        public static BeamSegment Trace(GameObject owner, Vector3 origin, Vector3 direction, float range, out RaycastHit nearest)
        {
            nearest = default;
            if (direction == Vector3.zero || !(range > 0f)) return BeamTrace.Resolve(origin, direction, range, null);

            float? distance = null;
            foreach (var hit in Physics.RaycastAll(origin, direction, range, CollisionLayers.SpellHitMask, QueryTriggerInteraction.Ignore))
            {
                if (OwnerFilter.Owns(owner, hit.collider.transform)) continue;
                if (distance != null && hit.distance >= distance.Value) continue;
                distance = hit.distance;
                nearest = hit;
            }
            return BeamTrace.Resolve(origin, direction, range, distance);
        }
    }
}

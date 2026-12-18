using UnityEngine;

namespace HexFall.Player.Locomotion
{
    // The physics half of the ground snap: casts the controller's lower sphere straight down and reports
    // the gap from the feet to the ground below plus the slope of the surface found.
    public static class GroundSnapCaster
    {
        // The cast sphere is this much narrower than the capsule so it does not catch a wall beside the body.
        public const float Inset = 0.02f;

        // capsuleCenter: world centre of the capsule; height/radius: the controller's. Colliders under ownRoot
        // are skipped. buffer receives the hits (its length bounds how many are considered).
        public static GroundSnapProbe Probe(Vector3 capsuleCenter, float height, float radius, float maxDistance,
            LayerMask layers, Transform ownRoot, RaycastHit[] buffer)
        {
            var lower = capsuleCenter + Vector3.down * (height * 0.5f - radius);
            var count = Physics.SphereCastNonAlloc(lower, radius - Inset, Vector3.down, buffer,
                maxDistance + Inset + 0.05f, layers, QueryTriggerInteraction.Ignore);

            var best = -1;
            for (var i = 0; i < count; i++)
            {
                if (ownRoot != null && buffer[i].collider.transform.IsChildOf(ownRoot)) continue;
                if (buffer[i].distance <= 0f) continue; // started inside it: not ground below
                if (best < 0 || buffer[i].distance < buffer[best].distance) best = i;
            }
            if (best < 0) return GroundSnapProbe.None;

            var hit = buffer[best];
            // The sphere's contact normal on an edge (a stair nosing) leans; the face under the point is the walkable surface.
            var normal = hit.normal;
            if (Physics.Raycast(hit.point + Vector3.up * 0.1f, Vector3.down, out var face, 0.3f, layers, QueryTriggerInteraction.Ignore)
                && (ownRoot == null || !face.collider.transform.IsChildOf(ownRoot)))
                normal = face.normal;
            // The sphere is narrower and its bottom sits Inset above the feet, so the feet are Inset closer to the ground than the cast travelled.
            return new GroundSnapProbe(hit.distance - Inset, Vector3.Angle(normal, Vector3.up));
        }
    }
}

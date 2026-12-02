using System;
using UnityEngine;

namespace HexFall.Net
{
    // The server's ground query: a sphere swept down from just above the sampled feet, on the layers the
    // motor itself treats as ground, ignoring triggers and the player's own colliders (its hurtbox). The pure
    // validator decides what the result means. Limits: it sees only static and already-simulated colliders on
    // the server, so ground that exists only on the owner (a locally spawned object) is not confirmed.
    // A sphere cast skips a collider that already overlaps its start (a slope or a step rising into the start
    // sphere), so those are measured with a ray straight down the cast axis against that collider alone: a floor
    // under the body counts at its surface, a wall that merely touches the sphere does not.
    public sealed class PhysicsGroundProbe : IGroundProbe
    {
        private const float StartAbove = 0.5f;
        private const int Capacity = 8;

        private readonly LayerMask _layers;
        private readonly Transform _ownRoot;
        private readonly float _radius;
        private readonly float _reach;
        private readonly Func<Vector3> _feetOffset;
        private readonly RaycastHit[] _hits = new RaycastHit[Capacity];

        // reach: how far below the position ground still matters (the validator's contact tolerance).
        // feetOffset: where the feet are relative to the probed position (the transform pivot); null probes from
        // the position itself. The result's GroundY is expressed against the position, so that
        // "position.y - GroundY" is the feet's height above the ground whichever offset is used.
        public PhysicsGroundProbe(LayerMask layers, Transform ownRoot, float radius, float reach, Func<Vector3> feetOffset = null)
        {
            _layers = layers;
            _ownRoot = ownRoot;
            _radius = Mathf.Max(0.01f, radius);
            _reach = Mathf.Max(0f, reach);
            _feetOffset = feetOffset;
        }

        public GroundProbeResult Probe(Vector3 position)
        {
            var offset = _feetOffset != null ? _feetOffset() : Vector3.zero;
            var origin = position + offset + Vector3.up * StartAbove;
            var length = StartAbove + _reach;
            var count = Physics.SphereCastNonAlloc(origin, _radius, Vector3.down, _hits, length, _layers, QueryTriggerInteraction.Ignore);

            var found = false;
            var bestDistance = float.MaxValue;
            var groundY = 0f;
            for (var i = 0; i < count; i++)
            {
                var hit = _hits[i];
                if (hit.collider == null || (_ownRoot != null && hit.collider.transform.IsChildOf(_ownRoot))) continue;

                float distance;
                float y;
                // A sphere that starts inside a collider reports distance 0 and a zero point: not a surface.
                if (hit.distance <= 0f && hit.point == Vector3.zero)
                {
                    if (!hit.collider.Raycast(new Ray(origin, Vector3.down), out var ray, length + _radius)) continue;
                    // Comparable with a cast distance: how far the sphere's centre would travel to touch there.
                    distance = Mathf.Max(0f, ray.distance - _radius);
                    y = ray.point.y;
                }
                else
                {
                    distance = hit.distance;
                    y = hit.point.y;
                }

                if (distance >= bestDistance) continue;
                bestDistance = distance;
                groundY = y;
                found = true;
            }
            return found ? new GroundProbeResult(true, groundY - offset.y) : GroundProbeResult.None;
        }
    }
}

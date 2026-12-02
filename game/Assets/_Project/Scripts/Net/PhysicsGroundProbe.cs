using UnityEngine;

namespace HexFall.Net
{
    // The server's ground query: a sphere swept down from just above the sampled position, on the layers the
    // motor itself treats as ground, ignoring triggers and the player's own colliders (its hurtbox). The pure
    // validator decides what the result means. Limits: it sees only static and already-simulated colliders on
    // the server, so ground that exists only on the owner (a locally spawned object) is not confirmed.
    public sealed class PhysicsGroundProbe : IGroundProbe
    {
        private const float StartAbove = 0.5f;
        private const int Capacity = 8;

        private readonly LayerMask _layers;
        private readonly Transform _ownRoot;
        private readonly float _radius;
        private readonly float _reach;
        private readonly RaycastHit[] _hits = new RaycastHit[Capacity];

        // reach: how far below the position ground still matters (the validator's contact tolerance).
        public PhysicsGroundProbe(LayerMask layers, Transform ownRoot, float radius, float reach)
        {
            _layers = layers;
            _ownRoot = ownRoot;
            _radius = Mathf.Max(0.01f, radius);
            _reach = Mathf.Max(0f, reach);
        }

        public GroundProbeResult Probe(Vector3 position)
        {
            var origin = position + Vector3.up * StartAbove;
            var count = Physics.SphereCastNonAlloc(origin, _radius, Vector3.down, _hits, StartAbove + _reach, _layers, QueryTriggerInteraction.Ignore);

            var found = false;
            var bestDistance = float.MaxValue;
            var groundY = 0f;
            for (var i = 0; i < count; i++)
            {
                var hit = _hits[i];
                if (hit.collider == null || (_ownRoot != null && hit.collider.transform.IsChildOf(_ownRoot))) continue;
                if (hit.distance >= bestDistance) continue;
                // A sphere that starts inside a collider reports distance 0 and a zero point: not a surface.
                if (hit.distance <= 0f && hit.point == Vector3.zero) continue;
                bestDistance = hit.distance;
                groundY = hit.point.y;
                found = true;
            }
            return found ? new GroundProbeResult(true, groundY) : GroundProbeResult.None;
        }
    }
}

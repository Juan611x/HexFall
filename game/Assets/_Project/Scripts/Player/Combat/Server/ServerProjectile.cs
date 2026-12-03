using HexFall.Player.Spells;
using UnityEngine;

namespace HexFall.Player.Server
{
    // Where a server-side projectile ended: the collider it struck and the point and surface normal, or Hit
    // false when it flew out its lifetime.
    public readonly struct ServerImpact
    {
        public readonly bool Hit;
        public readonly Collider Collider;
        public readonly Vector3 Point;
        public readonly Vector3 Normal;

        public ServerImpact(Collider collider, Vector3 point, Vector3 normal)
        {
            Hit = collider != null;
            Collider = collider;
            Point = point;
            Normal = normal;
        }
    }

    // One accepted shot, flown by the server: the pure ProjectileFlight (the same ballistics as the Bolt a player
    // sees) swept against the server's physics each step. Nothing is drawn; the clients draw their own replicas
    // and are told where this one struck. The owner's colliders are skipped, as they are offline.
    public sealed class ServerProjectile
    {
        private readonly ProjectileFlight _flight;
        private readonly GameObject _owner;
        private readonly float _sweepRadius;

        // baseRadius and fallbackLifetimeSeconds come from the bolt prefab the shot would use offline.
        public ServerProjectile(ushort castId, SpellId id, SpellDefinition spell, GameObject owner, Vector3 origin, Vector3 direction,
            float charge, int damage, float baseRadius, float fallbackLifetimeSeconds, byte shotIndex = 0)
        {
            CastId = castId;
            ShotIndex = shotIndex;
            Spell = id;
            Damage = damage;
            _owner = owner;
            var projectile = spell.Projectile;
            var look = BoltBallistics.LookOf(spell, charge);
            _sweepRadius = baseRadius * BoltBallistics.ScaleOf(projectile, look);
            _flight = BoltBallistics.FlightOf(origin, direction, projectile, look, fallbackLifetimeSeconds);
        }

        public ushort CastId { get; }

        // Which shot of a burst this is (0 for every other spell).
        public byte ShotIndex { get; }

        public SpellId Spell { get; }

        public int Damage { get; }

        public Vector3 Position => _flight.Position;

        public bool IsExpired => _flight.IsExpired;

        // Flies one step. True when the projectile is finished: it struck something (impact.Hit) or ran out of life.
        public bool Advance(float dt, out ServerImpact impact)
        {
            impact = default;
            if (_flight.IsExpired) return true;

            var (from, to) = _flight.Step(dt);
            var delta = to - from;
            var distance = delta.magnitude;
            if (distance > 1e-6f && ProjectileSweep.TryNearest(_owner, from, delta / distance, distance, _sweepRadius, out var hit))
            {
                impact = new ServerImpact(hit.collider, hit.point, hit.normal);
                return true;
            }
            return _flight.IsExpired;
        }
    }
}

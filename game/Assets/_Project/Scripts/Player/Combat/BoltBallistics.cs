using HexFall.Player.Spells;
using UnityEngine;

namespace HexFall.Player
{
    // How a projectile's size and flight follow from its spell: shared by the Bolt a player sees and the
    // flight the server simulates, so the two never drift apart.
    public static class BoltBallistics
    {
        // Speed used when a spell gives none that is usable (zero, negative or not a number).
        public const float FallbackSpeed = 30f;

        // A positive finite value, else the fallback: a spell with no speed or lifetime must not fire nothing or hover.
        public static float Usable(float value, float fallback) => value > 0f && !float.IsInfinity(value) ? value : fallback;

        public static ChargeLook LookOf(SpellDefinition spell, float charge) =>
            spell != null ? spell.LookAtCharge(charge) : new ChargeLook(1f, default, 1f);

        // Size of the projectile: the spell's size scale times the charge scale.
        public static float ScaleOf(SpellDefinition.ProjectileSettings projectile, ChargeLook look) =>
            (projectile.sizeScale > 0f ? projectile.sizeScale : 1f) * look.Scale;

        public static ProjectileFlight FlightOf(Vector3 origin, Vector3 direction, SpellDefinition.ProjectileSettings projectile,
            ChargeLook look, float fallbackLifetimeSeconds)
        {
            var velocity = direction.normalized * (Usable(projectile.speed, FallbackSpeed) * look.SpeedScale);
            // The domain takes an acceleration: the spell's weight times the world gravity (read here, not in the domain).
            return new ProjectileFlight(origin, velocity, projectile.weight * Physics.gravity.magnitude,
                projectile.curveDegreesPerSecond, Usable(projectile.lifetimeSeconds, fallbackLifetimeSeconds), projectile.drag);
        }
    }
}

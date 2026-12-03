using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using HexFall.Player.Server;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // What the server's physics does with an accepted cast: a projectile flown with the pure ProjectileFlight
    // and swept against the colliders, and a beam traced along the owner's aim. No Netcode here.
    public class ServerSimulationTests
    {
        private readonly List<Object> _made = new List<Object>();

        private sealed class Target : MonoBehaviour, ICombatTarget
        {
            public ulong Id = 77ul;
            public ulong CombatId => Id;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private T Track<T>(T o) where T : Object
        {
            _made.Add(o);
            return o;
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(target, value);

        private SpellDefinition Spell(float speed = 30f, float lifetime = 3f, float weight = 0f)
        {
            var spell = Track(ScriptableObject.CreateInstance<SpellDefinition>());
            Set(spell, "projectile", new SpellDefinition.ProjectileSettings
            {
                speed = speed, weight = weight, drag = 0f, curveDegreesPerSecond = 0f, sizeScale = 1f, lifetimeSeconds = lifetime,
            });
            return spell;
        }

        private GameObject Wall(Vector3 position, Vector3 size)
        {
            var wall = Track(new GameObject("Wall"));
            wall.transform.position = position;
            wall.AddComponent<BoxCollider>().size = size;
            Physics.SyncTransforms();
            return wall;
        }

        private static ServerProjectile Shoot(SpellDefinition spell, GameObject owner, Vector3 origin, Vector3 direction, float charge = 0f) =>
            new ServerProjectile(3, new SpellId(2), spell, owner, origin, direction, charge, 18, 0.15f, 3f);

        [Test]
        public void A_projectile_flies_until_it_reaches_a_collider_and_reports_the_impact_point()
        {
            Wall(new Vector3(0f, 0f, 5f), new Vector3(4f, 4f, 0.2f));
            var projectile = Shoot(Spell(), null, Vector3.zero, Vector3.forward);

            Assert.IsFalse(projectile.Advance(0.1f, out _), "3 m flown, still in the air");
            Assert.IsTrue(projectile.Advance(0.1f, out var impact));

            Assert.IsTrue(impact.Hit);
            Assert.AreEqual(4.9f, impact.Point.z, 0.05f, "front face of the wall");
            Assert.AreEqual(-1f, impact.Normal.z, 0.05f);
            Assert.IsNotNull(impact.Collider);
        }

        [Test]
        public void A_fast_projectile_does_not_tunnel_through_a_thin_collider()
        {
            Wall(new Vector3(0f, 0f, 5f), new Vector3(4f, 4f, 0.02f));
            var projectile = Shoot(Spell(speed: 300f), null, Vector3.zero, Vector3.forward);

            Assert.IsTrue(projectile.Advance(0.1f, out var impact), "one 30 m step covers the wall");
            Assert.IsTrue(impact.Hit);
        }

        [Test]
        public void A_projectile_ignores_the_colliders_of_its_owner()
        {
            var owner = Track(new GameObject("Owner"));
            var child = new GameObject("Hurtbox");
            child.transform.SetParent(owner.transform, false);
            child.AddComponent<BoxCollider>().size = new Vector3(2f, 2f, 2f);
            Physics.SyncTransforms();

            var projectile = Shoot(Spell(), owner, Vector3.zero, Vector3.forward);
            Assert.IsFalse(projectile.Advance(0.1f, out var impact));
            Assert.IsFalse(impact.Hit);
        }

        [Test]
        public void A_projectile_that_finds_nothing_expires_after_its_lifetime_without_an_impact()
        {
            var projectile = Shoot(Spell(lifetime: 1f), null, Vector3.zero, Vector3.forward);

            var finished = false;
            ServerImpact impact = default;
            for (var i = 0; i < 40 && !finished; i++) finished = projectile.Advance(0.05f, out impact);

            Assert.IsTrue(finished);
            Assert.IsFalse(impact.Hit);
            Assert.IsTrue(projectile.IsExpired);
        }

        [Test]
        public void The_impact_exposes_the_combat_target_under_the_collider_that_was_struck()
        {
            var target = Wall(new Vector3(0f, 0f, 5f), new Vector3(2f, 2f, 0.2f));
            target.AddComponent<Target>();
            var projectile = Shoot(Spell(), null, Vector3.zero, Vector3.forward);

            projectile.Advance(0.1f, out _);
            projectile.Advance(0.1f, out var impact);

            Assert.AreEqual(77ul, impact.Collider.GetComponentInParent<ICombatTarget>().CombatId);
        }

        [Test]
        public void A_projectile_carries_the_ids_the_server_gave_it()
        {
            var projectile = Shoot(Spell(), null, Vector3.zero, Vector3.forward);
            Assert.AreEqual((ushort)3, projectile.CastId);
            Assert.AreEqual(new SpellId(2), projectile.Spell);
            Assert.AreEqual(18, projectile.Damage);
        }

        [Test]
        public void A_beam_stops_at_the_first_collider_in_range_and_skips_its_owner()
        {
            var owner = Track(new GameObject("Owner"));
            var own = new GameObject("Own");
            own.transform.SetParent(owner.transform, false);
            own.transform.position = new Vector3(0f, 0f, 1f);
            own.AddComponent<BoxCollider>();
            Wall(new Vector3(0f, 0f, 6f), new Vector3(4f, 4f, 0.2f));

            var segment = BeamCast.Trace(owner, Vector3.zero, Vector3.forward, 20f, out var nearest);

            Assert.IsTrue(segment.Hit);
            Assert.AreEqual(5.9f, segment.Length, 0.05f);
            Assert.IsNotNull(nearest.collider);
            Assert.AreNotSame(own, nearest.collider.gameObject);
        }

        [Test]
        public void A_beam_that_reaches_nothing_within_its_range_does_not_hit()
        {
            Wall(new Vector3(0f, 0f, 30f), new Vector3(4f, 4f, 0.2f));
            var segment = BeamCast.Trace(null, Vector3.zero, Vector3.forward, 20f, out _);
            Assert.IsFalse(segment.Hit);
            Assert.AreEqual(20f, segment.Length, 1e-3f);
        }
    }
}

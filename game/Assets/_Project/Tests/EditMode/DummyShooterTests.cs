using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // A training dummy shooter fires its spell's bolt (look, impact and hit shell come from the spell) at its own
    // slow speed and damage, so the shot stays easy to read and parry. Without a spell it fires its plain bolt.
    public class DummyShooterTests
    {
        private readonly List<Object> _made = new List<Object>();

        private sealed class Target : MonoBehaviour, IDamageable
        {
            public readonly List<HitInfo> Hits = new List<HitInfo>();
            public void TakeHit(HitInfo hit) => Hits.Add(hit);
        }

        [TearDown]
        public void TearDown()
        {
            BoltPool.Clear();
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

        private Bolt NewBoltPrefab(string name)
        {
            var go = Track(new GameObject(name));
            go.SetActive(false);
            return go.AddComponent<Bolt>();
        }

        private SpellDefinition NewSpell(Bolt projectilePrefab)
        {
            var spell = Track(ScriptableObject.CreateInstance<SpellDefinition>());
            Set(spell, "color", new Color(1f, 0.33f, 0.07f, 1f));
            Set(spell, "projectilePrefab", projectilePrefab);
            Set(spell, "projectile", new SpellDefinition.ProjectileSettings
            {
                speed = 42f, weight = 0f, drag = 0f, curveDegreesPerSecond = 0f, sizeScale = 1f, lifetimeSeconds = 3f,
            });
            return spell;
        }

        private Target NewTarget(Vector3 at)
        {
            var go = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            go.transform.position = at;
            Physics.SyncTransforms();
            return go.AddComponent<Target>();
        }

        private DummyShooter NewShooter(Bolt plainBolt, SpellDefinition spell, float speed = 12f, int damage = 10)
        {
            var go = Track(new GameObject("Dummy"));
            go.AddComponent<TrainingDummy>();
            var shooter = go.AddComponent<DummyShooter>();
            Set(shooter, "boltPrefab", plainBolt);
            Set(shooter, "spell", spell);
            Set(shooter, "boltSpeed", speed);
            Set(shooter, "damage", damage);
            return shooter;
        }

        [Test]
        public void A_shooter_with_a_spell_fires_the_spells_bolt_and_its_hit_carries_the_spell()
        {
            var plain = NewBoltPrefab("PlainBolt");
            var fireball = NewBoltPrefab("Fireball");
            var spell = NewSpell(fireball);
            var target = NewTarget(new Vector3(0f, 0f, 2f));
            var shooter = NewShooter(plain, spell, speed: 30f, damage: 10);

            var bolt = shooter.Fire();
            _made.Add(bolt.gameObject);
            bolt.Advance(0.1f);

            Assert.AreSame(fireball, bolt.PoolKey, "the spell's own projectile is fired");
            Assert.AreEqual(1, target.Hits.Count);
            Assert.AreSame(spell, target.Hits[0].Spell, "the hit shell and impact need the spell");
            Assert.AreEqual(10, target.Hits[0].Damage, "the dummy keeps its own damage");
            Assert.AreSame(shooter.gameObject, target.Hits[0].Source);
        }

        [Test]
        public void A_spell_shot_flies_at_the_dummy_speed_not_the_spell_speed()
        {
            var spell = NewSpell(NewBoltPrefab("Fireball"));
            var shooter = NewShooter(NewBoltPrefab("PlainBolt"), spell, speed: 12f);

            var bolt = shooter.Fire();
            _made.Add(bolt.gameObject);
            bolt.Advance(0.5f);

            Assert.AreEqual(6f, bolt.transform.position.z, 0.01f, "12 m/s for half a second");
        }

        [Test]
        public void Firing_at_the_dummy_speed_leaves_the_spells_own_speed_alone()
        {
            var spell = NewSpell(NewBoltPrefab("Fireball"));
            var shooter = NewShooter(NewBoltPrefab("PlainBolt"), spell, speed: 12f);

            var bolt = shooter.Fire();
            _made.Add(bolt.gameObject);

            Assert.AreEqual(42f, spell.Projectile.speed, "players casting the same spell keep its speed");
        }

        [Test]
        public void Without_a_spell_the_shooter_fires_its_plain_bolt_with_no_spell_in_the_hit()
        {
            var plain = NewBoltPrefab("PlainBolt");
            var target = NewTarget(new Vector3(0f, 0f, 2f));
            var shooter = NewShooter(plain, null, speed: 30f);

            var bolt = shooter.Fire();
            _made.Add(bolt.gameObject);
            bolt.Advance(0.1f);

            Assert.AreSame(plain, bolt.PoolKey);
            Assert.AreEqual(1, target.Hits.Count);
            Assert.IsNull(target.Hits[0].Spell);
        }
    }
}

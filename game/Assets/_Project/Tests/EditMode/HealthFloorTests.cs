using System.Reflection;
using HexFall.Player;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // A health floor keeps a player alive at a minimum (the tutorial cannot be lost): damage stops at the floor.
    public class HealthFloorTests
    {
        [Test]
        public void Damage_stops_at_the_floor_and_reports_only_what_was_applied()
        {
            var health = new Health(100, 20);

            Assert.AreEqual(80, health.TakeDamage(90));
            Assert.AreEqual(20, health.Current);
            Assert.IsFalse(health.IsDead);
        }

        [Test]
        public void At_the_floor_further_damage_applies_nothing()
        {
            var health = new Health(100, 20);
            health.TakeDamage(80);

            Assert.AreEqual(0, health.TakeDamage(10));
            Assert.AreEqual(20, health.Current);
        }

        [Test]
        public void Healing_from_the_floor_works()
        {
            var health = new Health(100, 20);
            health.TakeDamage(500);

            Assert.AreEqual(30, health.Heal(30));
            Assert.AreEqual(50, health.Current);
        }

        [Test]
        public void Without_a_floor_health_still_reaches_zero()
        {
            var health = new Health(100);

            Assert.AreEqual(0, health.Floor);
            health.TakeDamage(500);
            Assert.IsTrue(health.IsDead);
        }

        [TestCase(-5, 0)]
        [TestCase(150, 100)]
        public void The_floor_is_kept_between_zero_and_max(int floor, int expected)
        {
            Assert.AreEqual(expected, new Health(100, floor).Floor);
        }

        [Test]
        public void Offline_vitals_with_a_floor_never_drop_below_it()
        {
            var go = new GameObject("Wizard");
            try
            {
                var combat = go.AddComponent<PlayerCombat>();
                Invoke(combat, "Awake");
                var vitals = go.AddComponent<PlayerVitals>();
                typeof(PlayerVitals).GetField("healthFloor", BindingFlags.NonPublic | BindingFlags.Instance)
                    .SetValue(vitals, 20);
                Invoke(vitals, "Awake");
                Invoke(vitals, "Start");

                vitals.TakeHit(new HitInfo(90, null, Vector3.zero, Vector3.up));
                vitals.TakeHit(new HitInfo(90, null, Vector3.zero, Vector3.up));

                Assert.AreEqual(20, vitals.Status.Health, "the floor holds; the wizard is not reset to full");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static void Invoke(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, null);
    }
}

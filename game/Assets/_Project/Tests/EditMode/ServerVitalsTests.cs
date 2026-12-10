using System.Reflection;
using HexFall.Player;
using HexFall.Player.Server;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // What a server-confirmed hit does to its target (HitResolution) and the compact picture of a combatant that
    // is replicated to every client (VitalsState). Pure code: the server and these tests share it.
    public class ServerVitalsTests
    {
        private static readonly Vector3 Point = new Vector3(1f, 2f, 3f);

        private SpellDefinition _base;
        private SpellRegistry _registry;
        private ServerCombatant _target;

        [SetUp]
        public void SetUp()
        {
            _base = ScriptableObject.CreateInstance<SpellDefinition>();
            _base.GetType().GetField("damage", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_base, 18);
            _registry = new SpellRegistry(_base, new SpellDefinition[0]);
            _target = new ServerCombatant(2ul, _registry, new CombatantSettings());
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_base);

        private HitRecord Hit(int damage, ulong target = 2ul) =>
            new HitRecord(1ul, target, _registry.BaseId, damage, Point, Vector3.up, ParryGrade.None);

        [Test]
        public void An_unshielded_hit_takes_its_full_damage_and_the_record_says_so()
        {
            var record = HitResolution.Resolve(Hit(18), _target, 10f, out var outcome);

            Assert.AreEqual(82, _target.Health.Current);
            Assert.AreEqual(18, record.Damage, "the record carries what the target took");
            Assert.AreEqual(ParryGrade.None, record.Result);
            Assert.AreEqual(18, outcome.Taken);
            Assert.AreEqual(2ul, record.Target);
            Assert.AreEqual(1ul, record.Attacker);
            Assert.AreEqual(Point, record.Point);
        }

        [Test]
        public void A_hit_inside_the_perfect_window_is_absorbed_and_graded()
        {
            Assert.IsTrue(_target.RaiseShield(10f));

            var record = HitResolution.Resolve(Hit(18), _target, 10.05f, out _);

            Assert.AreEqual(ParryGrade.Perfect, record.Result);
            Assert.AreEqual(0, record.Damage);
            Assert.AreEqual(100, _target.Health.Current);
        }

        [Test]
        public void A_hit_late_in_the_guard_is_partly_blocked()
        {
            Assert.IsTrue(_target.RaiseShield(10f));

            var record = HitResolution.Resolve(Hit(20), _target, 10.3f, out _);

            Assert.AreEqual(ParryGrade.Partial, record.Result);
            Assert.AreEqual(10, record.Damage);
            Assert.AreEqual(90, _target.Health.Current);
        }

        [Test]
        public void A_hit_on_the_world_or_on_something_that_is_not_a_combatant_is_left_alone()
        {
            var world = HitResolution.Resolve(Hit(18, HitRecord.World), _target, 10f, out var outcome);

            Assert.AreEqual(18, world.Damage);
            Assert.AreEqual(0, outcome.Taken);
            Assert.AreEqual(100, _target.Health.Current, "the world hit never reaches a combatant");

            var none = HitResolution.Resolve(Hit(18), null, 10f, out _);
            Assert.AreEqual(18, none.Damage, "no combatant behind the target: the record is unchanged");
        }

        [Test]
        public void A_lethal_hit_takes_only_the_health_left_and_flags_the_elimination()
        {
            _target.Health.TakeDamage(90);

            var record = HitResolution.Resolve(Hit(18), _target, 10f, out var outcome);

            Assert.AreEqual(10, record.Damage);
            Assert.IsTrue(outcome.Eliminated);
            Assert.IsFalse(_target.IsAlive);
        }

        [Test]
        public void A_dead_combatant_takes_nothing_more()
        {
            _target.Health.TakeDamage(100);

            var record = HitResolution.Resolve(Hit(18), _target, 10f, out var outcome);

            Assert.AreEqual(0, record.Damage);
            Assert.IsFalse(outcome.Eliminated, "only the hit that took the last health eliminates");
        }

        [Test]
        public void The_vitals_picture_follows_health_shield_and_guard()
        {
            // The guard window is set here, not inherited from the defaults: open from 10 to 10.4.
            var settings = new CombatantSettings { guardSeconds = 0.4f, perfectParrySeconds = 0.15f, parryToleranceSeconds = 0f };
            _target = new ServerCombatant(2ul, _registry, settings);

            var fresh = VitalsState.From(_target, 10f);
            Assert.AreEqual(100, fresh.Health);
            Assert.AreEqual(100, fresh.MaxHealth);
            Assert.AreEqual(3, fresh.ShieldCharges);
            Assert.AreEqual(3, fresh.MaxShieldCharges);
            Assert.IsFalse(fresh.Guarding);
            Assert.IsTrue(fresh.Alive);

            _target.RaiseShield(10f);

            // In time order: still guarding at 10.1, the hit lands after the window closed at 10.5, then the
            // picture after the hit.
            var guarding = VitalsState.From(_target, 10.1f);
            Assert.AreEqual(2, guarding.ShieldCharges, "raising the shield spent a charge");
            Assert.IsTrue(guarding.Guarding, "inside the guard window");

            HitResolution.Resolve(Hit(30), _target, 10.5f, out _);

            var after = VitalsState.From(_target, 10.6f);
            Assert.IsFalse(after.Guarding, "the guard window closed");
            Assert.AreEqual(70, after.Health);
        }

        [Test]
        public void The_vitals_picture_of_a_dead_combatant_is_not_alive()
        {
            _target.Health.TakeDamage(100);

            var state = VitalsState.From(_target, 10f);

            Assert.AreEqual(0, state.Health);
            Assert.IsFalse(state.Alive);
        }

        [Test]
        public void The_vitals_picture_is_rising_from_the_respawn_until_the_window_ends()
        {
            var settings = new CombatantSettings { riseSeconds = 1.5f };
            _target = new ServerCombatant(2ul, _registry, settings);

            Assert.IsFalse(VitalsState.From(_target, 10f).Rising, "never respawned: not rising");

            _target.Health.TakeDamage(100);
            _target.Respawn(20f);

            var rising = VitalsState.From(_target, 20.5f);
            Assert.IsTrue(rising.Rising, "inside the window");
            Assert.IsTrue(rising.Alive, "alive and rising come in the same picture");
            Assert.IsFalse(VitalsState.From(_target, 21.5f).Rising, "the window is over");
        }

        [Test]
        public void The_vitals_picture_stops_rising_when_the_combatant_dies_during_the_window()
        {
            _target.Respawn(20f);
            _target.Health.TakeDamage(100);

            var state = VitalsState.From(_target, 20.2f);

            Assert.IsFalse(state.Alive);
            Assert.IsFalse(state.Rising);
        }

        [Test]
        public void A_dead_combatant_cannot_raise_the_shield()
        {
            _target.Health.TakeDamage(100);

            Assert.IsFalse(_target.RaiseShield(10f));
            Assert.IsFalse(VitalsState.From(_target, 10f).Guarding);
        }
    }
}

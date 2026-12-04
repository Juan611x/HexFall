using System.Collections.Generic;
using System.Reflection;
using HexFall.Player.Server;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // What the server does with a player's request to take a pickup: reach, availability, what it gives, and the
    // respawn timer. Pure code, shared by the server and these tests.
    public class ServerPickupsTests
    {
        private SpellDefinition _base;
        private SpellDefinition _fire;
        private SpellDefinition _earth;
        private SpellRegistry _registry;
        private ServerCombatant _player;
        private ServerPickups _pickups;

        private static readonly Vector3 SpellSpot = new Vector3(10f, 0f, 0f);
        private static readonly Vector3 PotionSpot = new Vector3(0f, 0f, 10f);
        private static readonly Vector3 ShieldSpot = new Vector3(-10f, 0f, 0f);

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(target, value);

        private static SpellDefinition NewSpell(string name, float cooldown)
        {
            var spell = ScriptableObject.CreateInstance<SpellDefinition>();
            spell.name = name;
            Set(spell, "cooldownSeconds", cooldown);
            return spell;
        }

        [SetUp]
        public void SetUp()
        {
            _base = NewSpell("Base", 0.5f);
            _fire = NewSpell("Fire", 2f);
            _earth = NewSpell("Earth", 1f);
            _registry = new SpellRegistry(_base, new[] { _fire, _earth });
            _player = new ServerCombatant(1ul, _registry, new CombatantSettings());
            _pickups = new ServerPickups(new[]
            {
                new PickupSpot(PickupKind.Spell, _registry.IdOf(_fire), 0, SpellSpot, 0.9f, 20f),
                new PickupSpot(PickupKind.Heal, SpellId.None, 40, PotionSpot, 0.9f, 15f),
                new PickupSpot(PickupKind.ShieldRefill, SpellId.None, 0, ShieldSpot, 0.9f, 15f),
                new PickupSpot(PickupKind.Spell, _registry.IdOf(_earth), 0, SpellSpot + Vector3.right * 3f, 0.9f, 20f),
            });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var spell in new[] { _base, _fire, _earth }) Object.DestroyImmediate(spell);
        }

        // ---- ServerCombatant: heal and shield refill ----

        [Test]
        public void Heal_restores_up_to_the_missing_health_and_reports_what_it_gave()
        {
            _player.Health.TakeDamage(30);

            Assert.AreEqual(30, _player.Heal(100));
            Assert.AreEqual(100, _player.Health.Current);
        }

        [Test]
        public void Heal_gives_nothing_when_full_dead_or_not_positive()
        {
            Assert.AreEqual(0, _player.Heal(50), "full");
            _player.Health.TakeDamage(30);
            Assert.AreEqual(0, _player.Heal(0));
            Assert.AreEqual(0, _player.Heal(-5));
            _player.Health.TakeDamage(100);
            Assert.AreEqual(0, _player.Heal(50), "the dead are not revived by a potion");
            Assert.IsFalse(_player.IsAlive);
        }

        [Test]
        public void RefillShield_restores_every_charge_only_when_one_is_missing()
        {
            Assert.IsFalse(_player.RefillShield(1f), "full already");
            Assert.IsTrue(_player.RaiseShield(1f));
            Assert.AreEqual(2, _player.ShieldCharges(1.1f));

            Assert.IsTrue(_player.RefillShield(1.1f));

            Assert.AreEqual(3, _player.ShieldCharges(1.1f));
        }

        [Test]
        public void RefillShield_does_nothing_for_the_dead()
        {
            Assert.IsTrue(_player.RaiseShield(1f));
            _player.Health.TakeDamage(100);

            Assert.IsFalse(_player.RefillShield(1.1f));
        }

        // ---- spell pickups ----

        [Test]
        public void Taking_a_spell_pickup_makes_the_player_hold_that_spell()
        {
            var result = _pickups.TryCollect(0, _player, SpellSpot, 10f);

            Assert.AreEqual(PickupResult.Collected, result);
            Assert.AreEqual(_registry.IdOf(_fire), _player.HeldSpell);
        }

        [Test]
        public void Taking_a_spell_pickup_keeps_the_running_cooldown()
        {
            _player.Caster.Press(10f);
            var readyAt = _player.Caster.ReadyAt;

            _pickups.TryCollect(0, _player, SpellSpot, 10.1f);

            Assert.AreEqual(readyAt, _player.Caster.ReadyAt, 1e-4f, "the cooldown carries over (U1)");
        }

        [Test]
        public void A_taken_pickup_is_gone_for_everyone_until_its_respawn_time()
        {
            _pickups.TryCollect(0, _player, SpellSpot, 10f);

            Assert.IsFalse(_pickups.IsAvailable(0, 10.1f));
            Assert.IsFalse(_pickups.IsAvailable(0, 29.9f));
            Assert.IsTrue(_pickups.IsAvailable(0, 30f), "20 s later");
            var other = new ServerCombatant(2ul, _registry, new CombatantSettings());
            Assert.AreEqual(PickupResult.Unavailable, _pickups.TryCollect(0, other, SpellSpot, 15f));
            Assert.AreEqual(PickupResult.Collected, _pickups.TryCollect(0, other, SpellSpot, 30.5f));
            Assert.AreEqual(_registry.IdOf(_fire), other.HeldSpell);
        }

        [Test]
        public void A_pickup_of_the_spell_already_held_gives_nothing_and_stays_there()
        {
            Assert.IsTrue(_player.Hold(_registry.IdOf(_fire), 0f));

            Assert.AreEqual(PickupResult.NothingToGive, _pickups.TryCollect(0, _player, SpellSpot, 10f));

            Assert.IsTrue(_pickups.IsAvailable(0, 10.1f));
        }

        [Test]
        public void Taking_another_spell_pickup_replaces_the_held_spell()
        {
            _pickups.TryCollect(0, _player, SpellSpot, 10f);

            Assert.AreEqual(PickupResult.Collected, _pickups.TryCollect(3, _player, SpellSpot + Vector3.right * 3f, 11f));

            Assert.AreEqual(_registry.IdOf(_earth), _player.HeldSpell);
        }

        // ---- refusals ----

        [Test]
        public void A_pickup_the_server_does_not_know_is_refused()
        {
            Assert.AreEqual(PickupResult.UnknownPickup, _pickups.TryCollect(4, _player, SpellSpot, 10f));
            Assert.AreEqual(PickupResult.UnknownPickup, _pickups.TryCollect(-1, _player, SpellSpot, 10f));
            Assert.AreEqual(PickupResult.UnknownPickup, _pickups.TryCollect(200, _player, SpellSpot, 10f));
        }

        [Test]
        public void A_player_out_of_reach_is_refused_and_the_pickup_stays()
        {
            var far = SpellSpot + Vector3.forward * 5f;

            Assert.AreEqual(PickupResult.TooFar, _pickups.TryCollect(0, _player, far, 10f));

            Assert.IsTrue(_pickups.IsAvailable(0, 10f));
            Assert.AreEqual(_registry.BaseId, _player.HeldSpell);
        }

        [Test]
        public void Reach_is_the_pickups_radius_plus_the_tolerance()
        {
            // 0.9 + 1.5 = 2.4 m
            Assert.AreEqual(PickupResult.Collected, _pickups.TryCollect(0, _player, SpellSpot + Vector3.forward * 2.3f, 10f));
            var other = new ServerCombatant(2ul, _registry, new CombatantSettings());
            Assert.AreEqual(PickupResult.TooFar, _pickups.TryCollect(2, other, ShieldSpot + Vector3.forward * 2.5f, 10f));
        }

        [Test]
        public void The_reach_tolerance_is_tunable()
        {
            var strict = new ServerPickups(new[] { new PickupSpot(PickupKind.Spell, _registry.IdOf(_fire), 0, SpellSpot, 0.9f, 20f) },
                new PickupSettings { reachToleranceMeters = 0f });

            Assert.AreEqual(PickupResult.TooFar, strict.TryCollect(0, _player, SpellSpot + Vector3.forward * 1.2f, 10f));
            Assert.AreEqual(PickupResult.Collected, strict.TryCollect(0, _player, SpellSpot + Vector3.forward * 0.8f, 10f));
        }

        [Test]
        public void A_player_on_another_floor_is_out_of_reach()
        {
            Assert.AreEqual(PickupResult.TooFar, _pickups.TryCollect(0, _player, SpellSpot + Vector3.up * 5f, 10f));
        }

        [Test]
        public void A_dead_player_cannot_take_anything()
        {
            _player.Health.TakeDamage(100);

            Assert.AreEqual(PickupResult.Dead, _pickups.TryCollect(0, _player, SpellSpot, 10f));

            Assert.IsTrue(_pickups.IsAvailable(0, 10f));
            Assert.AreEqual(_registry.BaseId, _player.HeldSpell);
        }

        // ---- items ----

        [Test]
        public void A_healing_pickup_heals_and_is_gone_for_its_respawn_time()
        {
            _player.Health.TakeDamage(70);

            Assert.AreEqual(PickupResult.Collected, _pickups.TryCollect(1, _player, PotionSpot, 10f));

            Assert.AreEqual(70, _player.Health.Current, "40 of the 70 missing");
            Assert.IsFalse(_pickups.IsAvailable(1, 24.9f));
            Assert.IsTrue(_pickups.IsAvailable(1, 25f));
        }

        [Test]
        public void A_healing_pickup_is_not_spent_on_a_full_health_player()
        {
            Assert.AreEqual(PickupResult.NothingToGive, _pickups.TryCollect(1, _player, PotionSpot, 10f));

            Assert.IsTrue(_pickups.IsAvailable(1, 10.1f));
        }

        [Test]
        public void A_shield_refill_restores_the_charges_and_is_not_spent_on_a_full_shield()
        {
            Assert.AreEqual(PickupResult.NothingToGive, _pickups.TryCollect(2, _player, ShieldSpot, 10f));
            _player.RaiseShield(10f);

            Assert.AreEqual(PickupResult.Collected, _pickups.TryCollect(2, _player, ShieldSpot, 10.5f));

            Assert.AreEqual(3, _player.ShieldCharges(10.5f));
            Assert.IsFalse(_pickups.IsAvailable(2, 11f));
        }

        // ---- availability picture ----

        [Test]
        public void The_gone_mask_has_a_bit_for_every_pickup_that_is_not_there()
        {
            Assert.AreEqual(0ul, _pickups.GoneMask(10f));
            _pickups.TryCollect(0, _player, SpellSpot, 10f);
            _player.Health.TakeDamage(50);
            _pickups.TryCollect(1, _player, PotionSpot, 11f);

            Assert.AreEqual(0b0011ul, _pickups.GoneMask(12f));
            Assert.AreEqual(0b0001ul, _pickups.GoneMask(27f), "the potion is back at 26 s, the spell at 30 s");
            Assert.AreEqual(0ul, _pickups.GoneMask(30.5f));
        }

        [Test]
        public void More_pickups_than_the_mask_holds_are_refused()
        {
            var spots = new List<PickupSpot>();
            for (var i = 0; i <= ServerPickups.MaxPickups; i++) spots.Add(new PickupSpot(PickupKind.Heal, SpellId.None, 10, Vector3.zero, 1f, 5f));

            Assert.Throws<System.ArgumentException>(() => new ServerPickups(spots));
        }

        // ---- ids ----

        [Test]
        public void Pickup_ids_follow_the_hierarchy_path()
        {
            var paths = new List<int[]> { new[] { 2 }, new[] { 0, 3 }, new[] { 0, 1, 1 }, new[] { 0, 1 }, new[] { 1 } };

            paths.Sort(PickupOrder.Compare);

            CollectionAssert.AreEqual(new[] { new[] { 0, 1 }, new[] { 0, 1, 1 }, new[] { 0, 3 }, new[] { 1 }, new[] { 2 } }, paths);
        }

        [Test]
        public void Equal_paths_compare_equal()
        {
            Assert.AreEqual(0, PickupOrder.Compare(new[] { 1, 2 }, new[] { 1, 2 }));
        }
    }
}

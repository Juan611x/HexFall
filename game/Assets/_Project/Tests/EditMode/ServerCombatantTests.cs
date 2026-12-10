using HexFall.Player;
using HexFall.Player.Server;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The server's per-player combat state: health, shield, held spell and cooldown, judged on the server clock.
    public class ServerCombatantTests
    {
        private SpellDefinition _base;
        private SpellDefinition _fire;
        private SpellRegistry _registry;

        [SetUp]
        public void SetUp()
        {
            _base = ScriptableObject.CreateInstance<SpellDefinition>();
            _base.name = "Base";
            _fire = ScriptableObject.CreateInstance<SpellDefinition>();
            _fire.name = "Fire";
            _registry = new SpellRegistry(_base, new[] { _fire });
        }

        private ServerCombatant Combatant(CombatantSettings settings = null) =>
            new ServerCombatant(7ul, _registry, settings ?? new CombatantSettings());

        [Test]
        public void A_new_combatant_is_alive_at_full_health_and_holds_the_base_spell()
        {
            var c = Combatant();
            Assert.AreEqual(7ul, c.Id);
            Assert.IsTrue(c.IsAlive);
            Assert.AreEqual(100, c.Health.Current);
            Assert.AreEqual(_registry.BaseId, c.HeldSpell);
            Assert.AreEqual(3, c.ShieldCharges(0f));
        }

        [Test]
        public void An_unguarded_hit_takes_the_full_damage()
        {
            var c = Combatant();
            var r = c.ResolveHit(30, 1f);
            Assert.AreEqual(30, r.Taken);
            Assert.AreEqual(ParryGrade.None, r.Grade);
            Assert.IsFalse(r.Eliminated);
            Assert.AreEqual(70, c.Health.Current);
        }

        [Test]
        public void A_hit_right_after_the_shield_is_raised_is_a_perfect_parry()
        {
            var c = Combatant();
            Assert.IsTrue(c.RaiseShield(1f));
            var r = c.ResolveHit(30, 1.05f);
            Assert.AreEqual(ParryGrade.Perfect, r.Grade);
            Assert.AreEqual(0, r.Taken);
            Assert.AreEqual(100, c.Health.Current);
        }

        [Test]
        public void A_later_hit_in_the_guard_is_a_partial_parry()
        {
            var c = Combatant();
            c.RaiseShield(1f);
            var r = c.ResolveHit(30, 1.3f);
            Assert.AreEqual(ParryGrade.Partial, r.Grade);
            Assert.AreEqual(15, r.Taken);
        }

        [Test]
        public void The_parry_tolerance_favours_a_hit_that_lands_just_after_the_perfect_window()
        {
            var settings = new CombatantSettings { parryToleranceSeconds = 0.05f };
            var c = Combatant(settings);
            c.RaiseShield(1f);
            // Perfect lasts 0.15 s: 1.17 is 0.02 s late, inside the tolerance.
            Assert.AreEqual(ParryGrade.Perfect, c.ResolveHit(10, 1.17f).Grade);
        }

        [Test]
        public void A_hit_well_past_the_tolerance_is_not_forgiven()
        {
            var c = Combatant();
            c.RaiseShield(1f);
            Assert.AreEqual(ParryGrade.Partial, c.ResolveHit(10, 1.30f).Grade);
            Assert.AreEqual(ParryGrade.None, Combatant().ResolveHit(10, 5f).Grade);
        }

        [Test]
        public void Without_tolerance_the_window_is_exact()
        {
            var c = Combatant(new CombatantSettings { parryToleranceSeconds = 0f });
            c.RaiseShield(1f);
            Assert.AreEqual(ParryGrade.Partial, c.ResolveHit(10, 1.17f).Grade);
        }

        [Test]
        public void The_shield_cannot_be_raised_without_charges_or_during_its_own_guard()
        {
            var c = Combatant();
            Assert.IsTrue(c.RaiseShield(1f));
            Assert.IsFalse(c.RaiseShield(1.1f));
            Assert.IsTrue(c.RaiseShield(1.5f));
            Assert.IsTrue(c.RaiseShield(2f));
            Assert.IsFalse(c.RaiseShield(2.5f));
        }

        [Test]
        public void The_killing_hit_eliminates_once()
        {
            var c = Combatant();
            c.ResolveHit(60, 1f);
            var kill = c.ResolveHit(60, 2f);
            Assert.IsTrue(kill.Eliminated);
            Assert.AreEqual(40, kill.Taken);
            Assert.IsFalse(c.IsAlive);

            var after = c.ResolveHit(60, 3f);
            Assert.IsFalse(after.Eliminated);
            Assert.AreEqual(0, after.Taken);
        }

        [Test]
        public void A_negative_or_zero_damage_changes_nothing()
        {
            var c = Combatant();
            Assert.AreEqual(0, c.ResolveHit(0, 1f).Taken);
            Assert.AreEqual(0, c.ResolveHit(-5, 1f).Taken);
            Assert.AreEqual(100, c.Health.Current);
        }

        [Test]
        public void Respawn_restores_health_shield_and_the_base_spell()
        {
            var c = Combatant();
            c.RaiseShield(1f);
            c.ResolveHit(500, 2f);
            c.Respawn(10f);
            Assert.IsTrue(c.IsAlive);
            Assert.AreEqual(100, c.Health.Current);
            Assert.AreEqual(3, c.ShieldCharges(10f));
            Assert.AreEqual(_registry.BaseId, c.HeldSpell);
        }

        [Test]
        public void Holding_another_spell_keeps_the_running_cooldown()
        {
            var c = Combatant();
            Assert.IsTrue(c.Caster.Press(1f));
            c.Caster.Tick(1f);
            var readyAt = c.Caster.ReadyAt;
            Assert.Greater(readyAt, 1f);

            Assert.IsTrue(c.Hold(_registry.IdOf(_fire), 1.01f));
            Assert.AreEqual(_registry.IdOf(_fire), c.HeldSpell);
            Assert.GreaterOrEqual(c.Caster.ReadyAt, readyAt);
        }

        [Test]
        public void Holding_an_unknown_spell_is_refused()
        {
            var c = Combatant();
            Assert.IsFalse(c.Hold(new SpellId(99), 1f));
            Assert.IsFalse(c.Hold(SpellId.None, 1f));
            Assert.AreEqual(_registry.BaseId, c.HeldSpell);
        }

        [Test]
        public void A_respawned_combatant_rises_for_the_configured_time_and_ignores_hits_meanwhile()
        {
            var c = Combatant(new CombatantSettings { riseSeconds = 2f });
            c.ResolveHit(500, 1f);
            c.Respawn(10f);

            Assert.IsTrue(c.IsRising(10f));
            Assert.IsTrue(c.IsRising(11.9f));
            var hit = c.ResolveHit(30, 11f);
            Assert.AreEqual(0, hit.Taken);
            Assert.IsFalse(hit.Eliminated);
            Assert.AreEqual(100, c.Health.Current);
        }

        [Test]
        public void Hits_land_again_once_the_rise_is_over()
        {
            var c = Combatant(new CombatantSettings { riseSeconds = 2f, shieldCharges = 0 });
            c.ResolveHit(500, 1f);
            c.Respawn(10f);

            Assert.IsFalse(c.IsRising(12f));
            Assert.AreEqual(30, c.ResolveHit(30, 12f).Taken);
        }

        [Test]
        public void A_combatant_that_never_respawned_is_not_rising()
        {
            var c = Combatant();

            Assert.IsFalse(c.IsRising(0f));
            Assert.AreEqual(30, c.ResolveHit(30, 0f).Taken);
        }

        [Test]
        public void A_zero_rise_time_makes_the_respawn_vulnerable_at_once()
        {
            var c = Combatant(new CombatantSettings { riseSeconds = 0f, shieldCharges = 0 });
            c.ResolveHit(500, 1f);
            c.Respawn(10f);

            Assert.IsFalse(c.IsRising(10f));
            Assert.AreEqual(30, c.ResolveHit(30, 10f).Taken);
        }

        [Test]
        public void A_combatant_that_dies_while_the_window_is_open_is_no_longer_rising()
        {
            var c = Combatant(new CombatantSettings { riseSeconds = 100f });
            c.Respawn(0f);
            c.Health.TakeDamage(500);

            Assert.IsFalse(c.IsRising(1f));
        }
    }
}

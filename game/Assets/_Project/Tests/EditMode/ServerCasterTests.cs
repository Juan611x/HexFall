using System.Collections.Generic;
using System.Reflection;
using HexFall.Player.Server;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // What the server does with the casts a player's client reports: validate, start the cast on the
    // server's own caster (cooldown, channel ticks), and judge the follow-up shots of a burst.
    public class ServerCasterTests
    {
        private static readonly Vector3 Muzzle = new Vector3(0f, 1.3f, 0f);

        private SpellDefinition _base;
        private SpellDefinition _fire;
        private SpellDefinition _earth;
        private SpellDefinition _water;
        private SpellRegistry _registry;
        private ServerCombatant _combatant;
        private ServerCaster _caster;
        private readonly List<(ushort Id, int Damage)> _ticks = new List<(ushort, int)>();
        private readonly List<(ushort Id, float Seconds)> _ends = new List<(ushort, float)>();

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(target, value);

        private static SpellDefinition NewSpell(string name, CastPattern pattern, int damage, float cooldown)
        {
            var spell = ScriptableObject.CreateInstance<SpellDefinition>();
            spell.name = name;
            Set(spell, "pattern", pattern);
            Set(spell, "damage", damage);
            Set(spell, "cooldownSeconds", cooldown);
            return spell;
        }

        [SetUp]
        public void SetUp()
        {
            _base = NewSpell("Base", CastPattern.Single, 18, 0.5f);
            _fire = NewSpell("Fire", CastPattern.Charged, 0, 1f);
            Set(_fire, "charge", new SpellDefinition.ChargeSettings
            {
                maxChargeSeconds = 1f, baseDamage = 20, damageMode = ChargeDamageMode.Constant, constantMultiplier = 2f,
                minSizeScale = 1f, maxSizeScale = 1f, speedScaleAtMax = 1f,
            });
            _earth = NewSpell("Earth", CastPattern.Burst, 10, 1f);
            Set(_earth, "burst", new SpellDefinition.BurstSettings { count = 3, intervalSeconds = 0.2f, spreadDegrees = 5f });
            _water = NewSpell("Water", CastPattern.Channel, 0, 1f);
            Set(_water, "channel", new SpellDefinition.ChannelSettings
            {
                durationSeconds = 2f, ticksPerSecond = 4f, damagePerTick = 5, rangeMeters = 20f,
                cooldownPerChannelSecond = 0.5f, windUpTimeoutSeconds = 0.3f,
            });
            _registry = new SpellRegistry(_base, new[] { _fire, _earth, _water });
            _combatant = new ServerCombatant(1ul, _registry, new CombatantSettings());
            _caster = new ServerCaster(_combatant, new CastValidator());
            _ticks.Clear();
            _ends.Clear();
            _caster.ChannelTicked += (id, damage) => _ticks.Add((id, damage));
            _caster.ChannelEnded += (id, seconds) => _ends.Add((id, seconds));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var spell in new[] { _base, _fire, _earth, _water }) Object.DestroyImmediate(spell);
        }

        private CastRequest Request(SpellDefinition spell, float charge = 0f, Vector3? origin = null, Vector3? direction = null) =>
            new CastRequest(_registry.IdOf(spell), origin ?? Muzzle, direction ?? Vector3.forward, charge);

        private void Hold(SpellDefinition spell) => Assert.IsTrue(_combatant.Hold(_registry.IdOf(spell), 0f));

        [Test]
        public void A_single_shot_is_accepted_with_the_spell_damage_and_starts_the_cooldown()
        {
            var verdict = _caster.TryShot(1, 0, Request(_base), Muzzle, 10f);

            Assert.IsTrue(verdict.Accepted);
            Assert.AreEqual(CastRejection.None, verdict.Rejection);
            Assert.AreEqual(18, verdict.Damage);
            Assert.AreSame(_base, verdict.Spell);
            Assert.IsFalse(_combatant.Caster.IsReady(10.2f));
            Assert.AreEqual(CastRejection.NotReady, _caster.TryShot(2, 0, Request(_base), Muzzle, 10.2f).Rejection);
            Assert.IsTrue(_caster.TryShot(3, 0, Request(_base), Muzzle, 10.6f).Accepted);
        }

        [Test]
        public void A_request_inside_the_cooldown_slack_is_pressed_at_the_scheduled_time_so_the_cooldown_restarts_from_it()
        {
            Assert.IsTrue(_caster.TryShot(1, 0, Request(_base), Muzzle, 10f).Accepted);
            Assert.AreEqual(10.5f, _combatant.Caster.ReadyAt, 1e-4f);

            Assert.IsTrue(_caster.TryShot(2, 0, Request(_base), Muzzle, 10.47f).Accepted, "0.03 s early is inside the 0.05 s slack");

            Assert.AreEqual(11f, _combatant.Caster.ReadyAt, 1e-4f, "the next cooldown starts at the scheduled time, not the early arrival");
        }

        [Test]
        public void Rapid_requests_inside_the_slack_window_yield_at_most_one_shot_per_cooldown()
        {
            Assert.IsTrue(_caster.TryShot(1, 0, Request(_base), Muzzle, 10f).Accepted);

            var accepted = 0;
            for (ushort id = 2; id < 12; id++)
                if (_caster.TryShot(id, 0, Request(_base), Muzzle, 10.46f + 0.004f * id).Accepted) accepted++;

            Assert.AreEqual(1, accepted, "the first early request restarts the cooldown; the rest are still cooling down");
        }

        [Test]
        public void A_rejected_shot_leaves_the_cooldown_alone()
        {
            var far = Request(_base, origin: Muzzle + Vector3.right * 50f);
            Assert.AreEqual(CastRejection.OriginTooFar, _caster.TryShot(1, 0, far, Muzzle, 10f).Rejection);
            Assert.IsTrue(_combatant.Caster.IsReady(10f));
        }

        [Test]
        public void A_charged_shot_takes_its_damage_from_the_charge_the_request_reports_within_the_measured_hold()
        {
            Hold(_fire);
            _caster.ChargeStarted(9f);
            Assert.AreEqual(40, _caster.TryShot(1, 0, Request(_fire, 1f), Muzzle, 10f).Damage);
            _caster.ChargeStarted(11f);
            Assert.AreEqual(20, _caster.TryShot(2, 0, Request(_fire, 0.5f), Muzzle, 12f).Damage);
        }

        [Test]
        public void An_instant_full_charge_is_clamped_to_what_the_hold_allows()
        {
            Hold(_fire);
            _caster.ChargeStarted(10f);

            var verdict = _caster.TryShot(1, 0, Request(_fire, 1f), Muzzle, 10.01f);

            Assert.IsTrue(verdict.Accepted);
            Assert.AreEqual(20, verdict.Damage, "no full-charge multiplier after a 0.01 s hold");
            Assert.AreEqual((10.01f - 10f + 0.3f) / 1f, verdict.Charge, 1e-3f);
        }

        [Test]
        public void A_legit_hold_is_accepted_within_the_latency_tolerance()
        {
            Hold(_fire);
            _caster.ChargeStarted(10f);

            // The owner held 1 s (full); the messages arrived 0.8 s apart (jitter of 0.2 s, tolerance 0.3 s).
            var verdict = _caster.TryShot(1, 0, Request(_fire, 1f), Muzzle, 10.8f);

            Assert.AreEqual(40, verdict.Damage);
            Assert.AreEqual(1f, verdict.Charge, 1e-4f);
        }

        [Test]
        public void A_release_without_a_charge_start_gets_the_minimum_charge()
        {
            Hold(_fire);

            var verdict = _caster.TryShot(1, 0, Request(_fire, 1f), Muzzle, 10f);

            Assert.IsTrue(verdict.Accepted);
            Assert.AreEqual(0f, verdict.Charge);
            Assert.AreEqual(20, verdict.Damage);
        }

        [Test]
        public void A_charge_start_is_spent_by_the_shot_it_belongs_to()
        {
            Hold(_fire);
            _caster.ChargeStarted(9f);
            Assert.AreEqual(40, _caster.TryShot(1, 0, Request(_fire, 1f), Muzzle, 10f).Damage);

            Assert.AreEqual(0f, _caster.TryShot(2, 0, Request(_fire, 1f), Muzzle, 12f).Charge, "no new charge start: minimum");
        }

        [Test]
        public void The_charge_tolerance_is_tunable()
        {
            var tight = new ServerCaster(_combatant, new CastValidator(), new ServerCasterSettings { chargeToleranceSeconds = 0f });
            Hold(_fire);
            tight.ChargeStarted(10f);

            Assert.AreEqual(0.5f, tight.TryShot(1, 0, Request(_fire, 1f), Muzzle, 10.5f).Charge, 1e-3f);
        }

        // ---- a charge start belongs to one charge: every way of ending it without a shot spends it ----

        [Test]
        public void A_parry_cancels_the_charge_so_a_later_instant_tap_gets_the_minimum()
        {
            Hold(_fire);
            _caster.ChargeStarted(9f);

            Assert.IsTrue(_caster.Parry(9.5f));

            Assert.IsFalse(_caster.ChargeSeen);
            Assert.AreEqual(0f, _caster.TryShot(1, 0, Request(_fire, 1f), Muzzle, 12f).Charge);
        }

        [Test]
        public void A_spell_swap_cancels_the_charge()
        {
            Hold(_fire);
            _caster.ChargeStarted(9f);

            Hold(_earth);
            Hold(_fire);

            Assert.AreEqual(0f, _caster.TryShot(1, 0, Request(_fire, 1f), Muzzle, 12f).Charge);
        }

        [Test]
        public void A_charge_started_after_a_swap_counts()
        {
            Hold(_earth);
            _caster.ChargeStarted(9f);
            Hold(_fire);
            _caster.ChargeStarted(11.5f);

            Assert.IsTrue(_caster.ChargeSeen);
            Assert.AreEqual(1f, _caster.TryShot(1, 0, Request(_fire, 1f), Muzzle, 12.4f).Charge, 1e-4f);
        }

        [Test]
        public void A_refused_shot_spends_the_charge_start()
        {
            Hold(_fire);
            Assert.IsTrue(_caster.TryShot(1, 0, Request(_fire, 0f), Muzzle, 10f).Accepted);
            _caster.ChargeStarted(10.1f);

            Assert.AreEqual(CastRejection.NotReady, _caster.TryShot(2, 0, Request(_fire, 1f), Muzzle, 10.3f).Rejection);

            Assert.IsFalse(_caster.ChargeSeen);
            Assert.AreEqual(0f, _caster.TryShot(3, 0, Request(_fire, 1f), Muzzle, 20f).Charge, "the stale start is gone");
        }

        [Test]
        public void A_dead_player_cannot_leave_a_charge_start_behind()
        {
            Hold(_fire);
            _combatant.Health.TakeDamage(100);

            _caster.ChargeStarted(9f);

            Assert.IsFalse(_caster.ChargeSeen);
        }

        [Test]
        public void A_charge_started_before_dying_does_not_survive_the_respawn()
        {
            Hold(_fire);
            _caster.ChargeStarted(9f);
            _combatant.Health.TakeDamage(100);
            Assert.AreEqual(CastRejection.Dead, _caster.TryShot(1, 0, Request(_fire, 1f), Muzzle, 9.5f).Rejection);

            _combatant.Respawn(10f);
            Hold(_fire);

            Assert.AreEqual(0f, _caster.TryShot(2, 0, Request(_fire, 1f), Muzzle, 12f).Charge);
        }

        [Test]
        public void A_respawn_without_a_dead_shot_in_between_also_clears_the_charge()
        {
            Hold(_fire);
            _caster.ChargeStarted(9f);

            _combatant.Respawn(10f);
            Hold(_fire);

            Assert.AreEqual(0f, _caster.TryShot(1, 0, Request(_fire, 1f), Muzzle, 12f).Charge);
        }

        [Test]
        public void A_charge_start_older_than_the_maximum_age_is_discarded()
        {
            Hold(_fire);
            _caster.ChargeStarted(0f);

            Assert.AreEqual(0f, _caster.TryShot(1, 0, Request(_fire, 1f), Muzzle, 31f).Charge, "30 s default");
        }

        [Test]
        public void A_long_but_recent_hold_still_counts_as_full()
        {
            Hold(_fire);
            _caster.ChargeStarted(0f);

            Assert.AreEqual(1f, _caster.TryShot(1, 0, Request(_fire, 1f), Muzzle, 20f).Charge, 1e-4f);
        }

        [Test]
        public void The_maximum_charge_age_is_tunable()
        {
            var tight = new ServerCaster(_combatant, new CastValidator(), new ServerCasterSettings { maxChargeAgeSeconds = 2f });
            Hold(_fire);
            tight.ChargeStarted(10f);

            Assert.AreEqual(0f, tight.TryShot(1, 0, Request(_fire, 1f), Muzzle, 12.5f).Charge);
        }

        [Test]
        public void A_newer_charge_start_replaces_an_early_one_so_sending_early_gains_nothing()
        {
            Hold(_fire);
            _caster.ChargeStarted(5f);
            _caster.ChargeStarted(10f);

            Assert.AreEqual(0.31f, _caster.TryShot(1, 0, Request(_fire, 1f), Muzzle, 10.01f).Charge, 1e-3f);
        }

        [Test]
        public void A_shot_of_a_channel_spell_is_refused_as_the_wrong_pattern()
        {
            Hold(_water);
            Assert.AreEqual(CastRejection.WrongPattern, _caster.TryShot(1, 0, Request(_water), Muzzle, 10f).Rejection);
        }

        [Test]
        public void The_follow_up_shots_of_a_burst_are_accepted_in_order_and_on_time()
        {
            Hold(_earth);
            Assert.IsTrue(_caster.TryShot(7, 0, Request(_earth), Muzzle, 10f).Accepted);
            var second = _caster.TryShot(7, 1, Request(_earth), Muzzle, 10.2f);
            Assert.IsTrue(second.Accepted);
            Assert.AreEqual(10, second.Damage);
            Assert.IsTrue(_caster.TryShot(7, 2, Request(_earth), Muzzle, 10.41f).Accepted);
            Assert.AreEqual(CastRejection.OutOfSequence, _caster.TryShot(7, 3, Request(_earth), Muzzle, 10.6f).Rejection);
        }

        [Test]
        public void A_burst_shot_out_of_order_or_from_another_cast_is_refused()
        {
            Hold(_earth);
            Assert.IsTrue(_caster.TryShot(7, 0, Request(_earth), Muzzle, 10f).Accepted);
            Assert.AreEqual(CastRejection.OutOfSequence, _caster.TryShot(7, 2, Request(_earth), Muzzle, 10.4f).Rejection, "skipped index");
            Assert.AreEqual(CastRejection.OutOfSequence, _caster.TryShot(8, 1, Request(_earth), Muzzle, 10.2f).Rejection, "another cast id");
        }

        [Test]
        public void A_burst_shot_that_comes_much_earlier_than_its_schedule_is_refused()
        {
            Hold(_earth);
            Assert.IsTrue(_caster.TryShot(7, 0, Request(_earth), Muzzle, 10f).Accepted);
            Assert.AreEqual(CastRejection.BadTiming, _caster.TryShot(7, 1, Request(_earth), Muzzle, 10.01f).Rejection);
        }

        [Test]
        public void A_burst_shot_that_comes_far_too_late_is_refused()
        {
            Hold(_earth);
            Assert.IsTrue(_caster.TryShot(7, 0, Request(_earth), Muzzle, 10f).Accepted);
            Assert.AreEqual(CastRejection.BadTiming, _caster.TryShot(7, 1, Request(_earth), Muzzle, 13f).Rejection);
        }

        [Test]
        public void A_follow_up_with_a_bad_direction_is_refused_like_any_request()
        {
            Hold(_earth);
            Assert.IsTrue(_caster.TryShot(7, 0, Request(_earth), Muzzle, 10f).Accepted);
            var skewed = Request(_earth, direction: Vector3.forward * 3f);
            Assert.AreEqual(CastRejection.BadDirection, _caster.TryShot(7, 1, skewed, Muzzle, 10.2f).Rejection);
        }

        [Test]
        public void A_new_burst_cannot_start_while_the_last_one_is_running()
        {
            Hold(_earth);
            Assert.IsTrue(_caster.TryShot(7, 0, Request(_earth), Muzzle, 10f).Accepted);
            Assert.AreEqual(CastRejection.NotReady, _caster.TryShot(8, 0, Request(_earth), Muzzle, 10.1f).Rejection);
        }

        [Test]
        public void A_channel_starts_ticks_at_its_rate_and_ends_by_duration_with_its_cooldown()
        {
            Hold(_water);
            Assert.AreEqual(CastRejection.None, _caster.TryStartChannel(5, Request(_water), Muzzle, 10f));
            Assert.IsTrue(_caster.IsChannelling);
            Assert.AreEqual((ushort)5, _caster.ChannelCastId);

            _caster.Tick(10.5f);
            Assert.AreEqual(2, _ticks.Count);
            Assert.AreEqual((ushort)5, _ticks[0].Id);
            Assert.AreEqual(5, _ticks[0].Damage);

            _caster.Tick(12.1f);
            Assert.AreEqual(8, _ticks.Count);
            Assert.AreEqual(1, _ends.Count);
            Assert.AreEqual((ushort)5, _ends[0].Id);
            Assert.AreEqual(2f, _ends[0].Seconds, 1e-3f);
            Assert.IsFalse(_caster.IsChannelling);
            Assert.IsFalse(_combatant.Caster.IsReady(12.5f), "cooldown 1 s + 0.5 per channelled second");
            Assert.IsTrue(_combatant.Caster.IsReady(14.1f));
        }

        [Test]
        public void A_channel_can_be_ended_early_by_its_cast_id_only()
        {
            Hold(_water);
            Assert.AreEqual(CastRejection.None, _caster.TryStartChannel(5, Request(_water), Muzzle, 10f));
            Assert.IsFalse(_caster.EndChannel(6, 10.5f));
            Assert.IsTrue(_caster.IsChannelling);
            Assert.IsTrue(_caster.EndChannel(5, 10.5f));
            Assert.IsFalse(_caster.IsChannelling);
            Assert.AreEqual(1, _ends.Count);
            Assert.AreEqual(0.5f, _ends[0].Seconds, 1e-3f);
            Assert.IsFalse(_caster.EndChannel(5, 10.6f), "already ended");
        }

        [Test]
        public void A_channel_request_for_a_spell_that_is_not_a_channel_is_refused()
        {
            Assert.AreEqual(CastRejection.WrongPattern, _caster.TryStartChannel(1, Request(_base), Muzzle, 10f));
            Assert.IsFalse(_caster.IsChannelling);
        }

        [Test]
        public void A_second_channel_cannot_start_while_one_runs()
        {
            Hold(_water);
            Assert.AreEqual(CastRejection.None, _caster.TryStartChannel(5, Request(_water), Muzzle, 10f));
            Assert.AreEqual(CastRejection.NotReady, _caster.TryStartChannel(6, Request(_water), Muzzle, 10.5f));
        }

        [Test]
        public void The_aim_of_a_running_channel_follows_the_owner_updates_within_the_tolerances()
        {
            Hold(_water);
            _caster.TryStartChannel(5, Request(_water), Muzzle, 10f);
            var aimed = new Vector3(0.6f, 0f, 0.8f);

            Assert.IsTrue(_caster.UpdateAim(5, Muzzle + Vector3.up * 0.1f, aimed, Muzzle));
            Assert.AreEqual(aimed, _caster.AimDirection);
            Assert.AreEqual(Muzzle + Vector3.up * 0.1f, _caster.AimOrigin);

            Assert.IsFalse(_caster.UpdateAim(6, Muzzle, Vector3.forward, Muzzle), "another cast id");
            Assert.IsFalse(_caster.UpdateAim(5, Muzzle, Vector3.forward * 2f, Muzzle), "not a unit direction");
            Assert.IsFalse(_caster.UpdateAim(5, Muzzle + Vector3.right * 30f, Vector3.forward, Muzzle), "origin too far");
            Assert.AreEqual(aimed, _caster.AimDirection, "refused updates change nothing");
        }

        [Test]
        public void An_aim_update_with_no_channel_running_is_refused()
        {
            Assert.IsFalse(_caster.UpdateAim(5, Muzzle, Vector3.forward, Muzzle));
        }

        [Test]
        public void A_parry_raises_the_shield_and_ends_a_running_channel()
        {
            Hold(_water);
            _caster.TryStartChannel(5, Request(_water), Muzzle, 10f);

            Assert.IsTrue(_caster.Parry(10.5f));
            Assert.IsFalse(_caster.IsChannelling);
            Assert.AreEqual(1, _ends.Count);
            Assert.IsTrue(_combatant.Shield.IsGuarding(10.6f));
        }

        [Test]
        public void A_parry_with_no_charges_left_raises_nothing()
        {
            Assert.IsTrue(_caster.Parry(10f));
            Assert.IsTrue(_caster.Parry(11f));
            Assert.IsTrue(_caster.Parry(12f));
            Assert.IsFalse(_caster.Parry(13f));
        }

        [Test]
        public void A_dead_player_casts_nothing_and_a_dead_channel_is_refused()
        {
            _combatant.ResolveHit(500, 1f);
            Assert.AreEqual(CastRejection.Dead, _caster.TryShot(1, 0, Request(_base), Muzzle, 10f).Rejection);
            Hold(_water);
            Assert.AreEqual(CastRejection.Dead, _caster.TryStartChannel(2, Request(_water), Muzzle, 10f));
        }
    }
}

using HexFall.Player.Server;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The server's check of a cast request before it simulates anything: who may cast what, when, and from where.
    public class CastValidatorTests
    {
        private SpellDefinition _base;
        private SpellDefinition _fire;
        private SpellRegistry _registry;
        private ServerCombatant _caster;
        private CastValidator _validator;

        private static readonly Vector3 Muzzle = new Vector3(2f, 1.5f, 3f);

        [SetUp]
        public void SetUp()
        {
            _base = ScriptableObject.CreateInstance<SpellDefinition>();
            _base.name = "Base";
            _fire = ScriptableObject.CreateInstance<SpellDefinition>();
            _fire.name = "Fire";
            _registry = new SpellRegistry(_base, new[] { _fire });
            _caster = new ServerCombatant(1ul, _registry, new CombatantSettings());
            _validator = new CastValidator();
        }

        private CastRequest Request(Vector3? origin = null, Vector3? dir = null, float charge = 0f, SpellId? spell = null) =>
            new CastRequest(spell ?? _registry.BaseId, origin ?? Muzzle, dir ?? Vector3.forward, charge);

        private CastRejection Check(CastRequest request, float now = 5f) => _validator.Validate(request, _caster, Muzzle, now);

        [Test]
        public void A_well_formed_request_for_the_held_spell_is_accepted()
        {
            Assert.AreEqual(CastRejection.None, Check(Request()));
        }

        [Test]
        public void A_request_for_a_spell_that_is_not_held_is_refused()
        {
            Assert.AreEqual(CastRejection.WrongSpell, Check(Request(spell: _registry.IdOf(_fire))));
        }

        [Test]
        public void A_request_for_an_unknown_spell_is_refused()
        {
            Assert.AreEqual(CastRejection.UnknownSpell, Check(Request(spell: new SpellId(42))));
            Assert.AreEqual(CastRejection.UnknownSpell, Check(Request(spell: SpellId.None)));
        }

        [Test]
        public void A_dead_player_cannot_cast()
        {
            _caster.ResolveHit(500, 1f);
            Assert.AreEqual(CastRejection.Dead, Check(Request()));
        }

        [Test]
        public void A_cast_during_the_cooldown_is_refused_and_accepted_once_it_ends()
        {
            Assert.IsTrue(_caster.Caster.Press(5f));
            _caster.Caster.Tick(5f);
            var readyAt = _caster.Caster.ReadyAt;
            Assert.AreEqual(CastRejection.NotReady, Check(Request(), readyAt - 0.5f));
            Assert.AreEqual(CastRejection.None, Check(Request(), readyAt + 0.01f));
        }

        [Test]
        public void A_small_cooldown_slack_forgives_network_jitter()
        {
            var strict = new CastValidator(new CastValidationSettings { cooldownSlackSeconds = 0f });
            Assert.IsTrue(_caster.Caster.Press(5f));
            _caster.Caster.Tick(5f);
            var readyAt = _caster.Caster.ReadyAt;
            var early = readyAt - 0.02f;
            Assert.AreEqual(CastRejection.NotReady, strict.Validate(Request(), _caster, Muzzle, early));
            Assert.AreEqual(CastRejection.None, _validator.Validate(Request(), _caster, Muzzle, early));
        }

        [Test]
        public void A_direction_that_is_not_finite_or_not_unit_length_is_refused()
        {
            Assert.AreEqual(CastRejection.BadDirection, Check(Request(dir: new Vector3(float.NaN, 0f, 1f))));
            Assert.AreEqual(CastRejection.BadDirection, Check(Request(dir: new Vector3(float.PositiveInfinity, 0f, 0f))));
            Assert.AreEqual(CastRejection.BadDirection, Check(Request(dir: Vector3.zero)));
            Assert.AreEqual(CastRejection.BadDirection, Check(Request(dir: new Vector3(0f, 0f, 3f))));
            Assert.AreEqual(CastRejection.None, Check(Request(dir: new Vector3(0f, 0.001f, 1f).normalized)));
        }

        [Test]
        public void An_origin_far_from_the_server_known_one_is_refused()
        {
            Assert.AreEqual(CastRejection.OriginTooFar, Check(Request(origin: Muzzle + new Vector3(5f, 0f, 0f))));
            Assert.AreEqual(CastRejection.None, Check(Request(origin: Muzzle + new Vector3(0.5f, 0f, 0f))));
        }

        [Test]
        public void A_non_finite_origin_is_refused()
        {
            Assert.AreEqual(CastRejection.OriginTooFar, Check(Request(origin: new Vector3(float.NaN, 0f, 0f))));
        }

        [Test]
        public void A_charge_outside_zero_to_one_is_refused()
        {
            Assert.AreEqual(CastRejection.BadCharge, Check(Request(charge: -0.1f)));
            Assert.AreEqual(CastRejection.BadCharge, Check(Request(charge: 1.5f)));
            Assert.AreEqual(CastRejection.BadCharge, Check(Request(charge: float.NaN)));
            Assert.AreEqual(CastRejection.None, Check(Request(charge: 1f)));
        }

        [Test]
        public void Validating_changes_no_state()
        {
            Check(Request());
            Assert.AreEqual(float.NegativeInfinity, _caster.Caster.ReadyAt);
        }
    }
}

using System;
using HexFall.Player.Spells;

namespace HexFall.Player.Server
{
    // Shield and health numbers of a server-side player, with the values the wizard ships with, plus the
    // parry tolerance. Tolerance: the server judges a parry at the time the hit reaches it, which is later
    // than what the defender saw on screen, so a hit that lands up to this long after the perfect or guard
    // window closed is still graded as inside it. 0.05 s is about 1.5 ticks at 30 Hz; raise it if honest
    // players report parries that did not count, lower it if it makes the shield too forgiving.
    [Serializable]
    public sealed class CombatantSettings
    {
        public int maxHealth = 100;
        public int shieldCharges = 3;
        public float chargeRechargeSeconds = 6f;
        public float perfectParrySeconds = 0.15f;
        public float guardSeconds = 0.4f;
        public float partialBlock = 0.5f;
        public float parryToleranceSeconds = 0.05f;
        // After a respawn the player rises from the respawn circle for this long and cannot be hurt.
        public float riseSeconds = RespawnRiseWindow.DefaultSeconds;
    }

    // What one hit did to a combatant.
    public readonly struct HitOutcome
    {
        public readonly ParryGrade Grade;
        public readonly int Taken;
        public readonly int Absorbed;
        // True only on the hit that took the last health.
        public readonly bool Eliminated;

        public HitOutcome(ParryGrade grade, int taken, int absorbed, bool eliminated)
        {
            Grade = grade;
            Taken = taken;
            Absorbed = absorbed;
            Eliminated = eliminated;
        }
    }

    // The authoritative combat state of one player on the server: health, shield, the held spell and its
    // cooldown. Pure and clock-free: every call takes the server time, so tests and the server share it.
    public sealed class ServerCombatant
    {
        private readonly SpellRegistry _registry;
        private readonly CombatantSettings _settings;
        private readonly ShieldState _shield;
        private readonly RespawnRiseWindow _rise = new RespawnRiseWindow();

        public ServerCombatant(ulong id, SpellRegistry registry, CombatantSettings settings)
        {
            Id = id;
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Health = new Health(_settings.maxHealth);
            _shield = NewShield(_settings);
            HeldSpell = registry.BaseId;
            Caster = new SpellCaster(registry.Base.ToCastConfig());
        }

        public ulong Id { get; }

        public Health Health { get; }

        public bool IsAlive => !Health.IsDead;

        public SpellId HeldSpell { get; private set; }

        public SpellCaster Caster { get; private set; }

        public ShieldState Shield => _shield;

        public SpellRegistry Registry => _registry;

        public int ShieldCharges(float now) => _shield.Charges(now);

        public int MaxShieldCharges => _shield.MaxCharges;

        // True while the player rises from the respawn circle after a respawn: it takes no damage.
        public bool IsRising(float now) => IsAlive && _rise.IsRising(now);

        public bool IsGuarding(float now) => IsAlive && _shield.IsGuarding(now);

        public bool RaiseShield(float now) => IsAlive && _shield.TryRaise(now);

        // Holds another registered spell; the running cooldown carries over. False for an unknown id.
        public bool Hold(SpellId id, float now)
        {
            if (!_registry.TryGet(id, out var spell)) return false;
            var old = Caster;
            Caster = new SpellCaster(spell.ToCastConfig());
            Caster.InheritCooldown(old.ReadyAt, old.CooldownStart);
            HeldSpell = id;
            return true;
        }

        // Restores up to `amount` health; returns what was restored (0 when full, dead or amount <= 0).
        public int Heal(int amount) => IsAlive ? Health.Heal(amount) : 0;

        // Restores every shield charge. False when none was missing or the player is dead.
        public bool RefillShield(float now) => IsAlive && _shield.Refill(now);

        // `now` is the server time the hit reached the server.
        public HitOutcome ResolveHit(int damage, float now)
        {
            if (!IsAlive || damage <= 0 || _rise.IsRising(now)) return new HitOutcome(ParryGrade.None, 0, 0, false);

            var judged = now;
            var tolerance = _settings.parryToleranceSeconds;
            if (tolerance > 0f && _shield.GradeAt(now - tolerance) > _shield.GradeAt(now)) judged = now - tolerance;

            var result = _shield.Resolve(damage, judged);
            // Never more than the health that was left.
            var taken = Health.TakeDamage(result.Taken);
            return new HitOutcome(result.Grade, taken, result.Absorbed, Health.IsDead);
        }

        // Back in the match: full health and shield, the base spell and no cooldown.
        public void Respawn(float now)
        {
            Health.Reset();
            _rise.Start(now, _settings.riseSeconds);
            _shield.Refill(now);
            HeldSpell = _registry.BaseId;
            Caster = new SpellCaster(_registry.Base.ToCastConfig());
        }

        private static ShieldState NewShield(CombatantSettings s) =>
            new ShieldState(s.shieldCharges, s.chargeRechargeSeconds, s.perfectParrySeconds, s.guardSeconds, s.partialBlock);
    }
}

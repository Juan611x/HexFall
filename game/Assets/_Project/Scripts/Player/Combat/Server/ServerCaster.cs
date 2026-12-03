using System;
using HexFall.Player.Spells;
using UnityEngine;

namespace HexFall.Player.Server
{
    // Timing tolerances of a burst's follow-up shots, which are judged against the schedule of the burst
    // instead of the cooldown. A shot may come this much earlier than its slot (jitter between the owner's
    // clock and the arrival of its messages) and up to the lag limit later (a stalled link).
    [Serializable]
    public sealed class ServerCasterSettings
    {
        public float burstLeadSeconds = 0.15f;
        public float burstLagSeconds = 1f;
        // Latency and jitter the server forgives when it measures how long the owner held a charge: the charge
        // start and the release arrive as two messages, so their spacing differs from the owner's hold by about
        // the difference of two trips.
        public float chargeToleranceSeconds = 0.3f;
        // Oldest a charge start may be when the shot arrives; a longer-held start is discarded and the shot gets
        // the minimum charge. A charge only matters up to its maximum, so a start this old is a charge the
        // client abandoned (or a client sitting on an early start), not a hold worth more. Raise it if players
        // may hold a charged spell longer than this before releasing.
        public float maxChargeAgeSeconds = 30f;
    }

    // What the server decided about one shot request. Damage is what the shot is worth before any shield: it
    // comes from the spell (and the charge the request reports for a charged spell), never from the client.
    public readonly struct ShotVerdict
    {
        public readonly CastRejection Rejection;
        public readonly SpellDefinition Spell;
        public readonly int Damage;
        // The charge the server accepts for the shot (a charged spell: the reported one bounded by the measured
        // hold; any other spell: the reported one, which has no effect).
        public readonly float Charge;

        public ShotVerdict(CastRejection rejection, SpellDefinition spell, int damage, float charge = 0f)
        {
            Rejection = rejection;
            Spell = spell;
            Damage = damage;
            Charge = charge;
        }

        public bool Accepted => Rejection == CastRejection.None;

        public static ShotVerdict Refused(CastRejection rejection) => new ShotVerdict(rejection, null, 0);
    }

    // The server's side of one player's casting, pure and clock-free (every call takes the server time). It
    // validates what the owner's client reports (CastValidator), starts the cast on the combatant's own
    // SpellCaster so the cooldown, channel ticks and channel end are the server's, and follows a burst and a
    // channel across the messages that make them up. It simulates nothing physical: the caller flies the
    // projectiles and traces the beam from what this accepts.
    public sealed class ServerCaster
    {
        private readonly ServerCombatant _combatant;
        private readonly CastValidator _validator;
        private readonly ServerCasterSettings _settings;
        private SpellCaster _bound;

        private bool _chargeSeen;
        private float _chargeStart;

        private bool _burstActive;
        private ushort _burstCast;
        private SpellId _burstSpell;
        private float _burstStart;
        private float _burstInterval;
        private int _burstCount;
        private int _burstNext;

        public ServerCaster(ServerCombatant combatant, CastValidator validator, ServerCasterSettings settings = null)
        {
            _combatant = combatant ?? throw new ArgumentNullException(nameof(combatant));
            _validator = validator ?? throw new ArgumentNullException(nameof(validator));
            _settings = settings ?? new ServerCasterSettings();
        }

        // Damage of one tick of the running channel, with the cast id that started it.
        public event Action<ushort, int> ChannelTicked;

        // The running channel ended (duration, release, parry): the cast id and the seconds it ran.
        public event Action<ushort, float> ChannelEnded;

        public bool IsChannelling { get; private set; }

        // 0 when no channel runs.
        public ushort ChannelCastId { get; private set; }

        public SpellDefinition ChannelSpell { get; private set; }

        // The latest origin and direction the owner reported for the running channel.
        public Vector3 AimOrigin { get; private set; }

        public Vector3 AimDirection { get; private set; }

        // One shot of a Single, Charged or Burst spell. Shot 0 starts the cast (full validation, cooldown); the
        // later shots of a burst must continue it on schedule.
        public ShotVerdict TryShot(ushort castId, int shotIndex, in CastRequest request, Vector3 serverOrigin, float now)
        {
            Bind();
            if (_combatant.Registry.TryGet(request.Spell, out var spell) && spell.Pattern == CastPattern.Channel)
                return ShotVerdict.Refused(CastRejection.WrongPattern);

            if (shotIndex > 0) return FollowUp(castId, shotIndex, request, serverOrigin, now);

            // Whatever happens to this request, the charge start it may belong to is spent here: a refused shot
            // (dead, not ready, too far) must not leave it behind for a later instant tap.
            var chargeStart = TakeChargeStart(now);

            var rejection = _validator.Validate(request, _combatant, serverOrigin, now);
            if (rejection != CastRejection.None) return ShotVerdict.Refused(rejection);

            var config = spell.ToCastConfig().Sanitized();
            var caster = _combatant.Caster;
            // A request inside the cooldown slack is honoured, and the cast counts from the moment the cooldown
            // ends, so the next cooldown restarts from there and N rapid requests give one shot per cooldown.
            var pressAt = Mathf.Max(now, caster.ReadyAt);
            if (!caster.Press(pressAt)) return ShotVerdict.Refused(CastRejection.NotReady);
            switch (config.Pattern)
            {
                case CastPattern.Charged:
                    // The server cannot watch the hold, so it releases at once and bounds the charge the request
                    // reports by the time between the owner's charge start and this release.
                    caster.Release(pressAt);
                    var charge = BoundCharge(config, request.Charge, chargeStart, now);
                    return Accepted(spell, ChargeDamage.Damage(config, charge), charge);
                case CastPattern.Burst:
                    BeginBurst(castId, request.Spell, config, pressAt);
                    return Accepted(spell, config.Damage, request.Charge);
                default:
                    return Accepted(spell, config.Damage, request.Charge);
            }
        }

        // The owner began charging (its charge-start message arrived at `now`). A dead player is not charging, and
        // a swapped or respawned caster ends the charge before it (Bind), so the start always belongs to the
        // spell held now. A newer start replaces an older one: sending early gains nothing, the hold is measured
        // from the latest.
        public void ChargeStarted(float now)
        {
            Bind();
            if (!_combatant.IsAlive) return;
            _chargeSeen = true;
            _chargeStart = now;
        }

        public bool ChargeSeen => _chargeSeen;

        // The charge ended without a shot (parry, swap, death): forget the start.
        private void CancelCharge() => _chargeSeen = false;

        // The pending charge start, spent: NaN when there is none, or it is older than the maximum age.
        private float TakeChargeStart(float now)
        {
            var seen = _chargeSeen;
            _chargeSeen = false;
            if (!seen || !_combatant.IsAlive) return float.NaN;
            var maxAge = _settings.maxChargeAgeSeconds;
            if (maxAge > 0f && now - _chargeStart > maxAge) return float.NaN;
            return _chargeStart;
        }

        // The reported charge, capped by what the measured hold allows (plus the latency tolerance). With no
        // usable charge start, the minimum.
        private float BoundCharge(CastConfig config, float reported, float chargeStart, float now)
        {
            if (float.IsNaN(chargeStart)) return 0f;
            var held = Mathf.Max(0f, now - chargeStart) + Mathf.Max(0f, _settings.chargeToleranceSeconds);
            var allowed = config.MaxChargeSeconds <= 0f ? 1f : Mathf.Clamp01(held / config.MaxChargeSeconds);
            return Mathf.Clamp(Mathf.Min(reported, allowed), 0f, 1f);
        }

        // The start of a channel (the owner's press, or its pose reached): the server has no animation to wait for.
        public CastRejection TryStartChannel(ushort castId, in CastRequest request, Vector3 serverOrigin, float now)
        {
            Bind();
            if (!_combatant.Registry.TryGet(request.Spell, out var spell)) return CastRejection.UnknownSpell;
            if (spell.Pattern != CastPattern.Channel) return CastRejection.WrongPattern;

            var rejection = _validator.Validate(request, _combatant, serverOrigin, now);
            if (rejection != CastRejection.None) return rejection;

            var caster = _combatant.Caster;
            if (!caster.Press(now)) return CastRejection.NotReady;
            if (caster.IsWindingUp) caster.PoseReached(now);
            if (!caster.IsBusy) return CastRejection.NotReady;

            IsChannelling = true;
            ChannelCastId = castId;
            ChannelSpell = spell;
            AimOrigin = request.Origin;
            AimDirection = request.Direction;
            return CastRejection.None;
        }

        // The owner's low-rate aim of the running channel. False (and nothing changes) for another cast, a
        // direction that is not a unit vector, or an origin the server cannot believe.
        public bool UpdateAim(ushort castId, Vector3 origin, Vector3 direction, Vector3 serverOrigin)
        {
            if (!IsChannelling || castId != ChannelCastId) return false;
            if (!_validator.IsUnitDirection(direction) || !_validator.OriginWithin(origin, serverOrigin)) return false;
            AimOrigin = origin;
            AimDirection = direction;
            return true;
        }

        // The owner let go of the channel. False when that cast is not the running one.
        public bool EndChannel(ushort castId, float now)
        {
            if (!IsChannelling || castId != ChannelCastId) return false;
            Bind();
            _combatant.Caster.Release(now);
            return true;
        }

        // A parry press: raises the shield and interrupts whatever the player was casting, as it does offline.
        public bool Parry(float now)
        {
            if (!_combatant.RaiseShield(now)) return false;
            Bind();
            _combatant.Caster.Cancel(now);
            _burstActive = false;
            CancelCharge();
            return true;
        }

        // Lets the combatant's caster emit what is due: channel ticks, the end of a channel.
        public void Tick(float now)
        {
            Bind();
            _combatant.Caster.Tick(now);
            if (_burstActive && now > _burstStart + _burstInterval * _burstCount + _settings.burstLagSeconds) _burstActive = false;
        }

        private ShotVerdict FollowUp(ushort castId, int shotIndex, in CastRequest request, Vector3 serverOrigin, float now)
        {
            if (!_burstActive || castId != _burstCast || request.Spell != _burstSpell || shotIndex != _burstNext || shotIndex >= _burstCount)
                return ShotVerdict.Refused(CastRejection.OutOfSequence);

            var due = _burstStart + shotIndex * _burstInterval;
            if (now < due - _settings.burstLeadSeconds || now > due + _settings.burstLagSeconds)
                return ShotVerdict.Refused(CastRejection.BadTiming);

            var rejection = _validator.ValidateShape(request, _combatant, serverOrigin);
            if (rejection != CastRejection.None) return ShotVerdict.Refused(rejection);

            _combatant.Registry.TryGet(request.Spell, out var spell);
            _burstNext++;
            if (_burstNext >= _burstCount) _burstActive = false;
            return Accepted(spell, spell.ToCastConfig().Sanitized().Damage);
        }

        private void BeginBurst(ushort castId, SpellId id, CastConfig config, float now)
        {
            _burstActive = config.BurstCount > 1;
            _burstCast = castId;
            _burstSpell = id;
            _burstStart = now;
            _burstInterval = config.BurstIntervalSeconds;
            _burstCount = config.BurstCount;
            _burstNext = 1;
        }

        private static ShotVerdict Accepted(SpellDefinition spell, int damage, float charge = 0f) => new ShotVerdict(CastRejection.None, spell, damage, charge);

        // The combatant swaps its SpellCaster when it holds another spell; follow the current one.
        private void Bind()
        {
            var current = _combatant.Caster;
            if (ReferenceEquals(current, _bound)) return;
            if (_bound != null)
            {
                _bound.ChannelTicked -= OnTick;
                _bound.ChannelEnded -= OnEnd;
            }
            _bound = current;
            _bound.ChannelTicked += OnTick;
            _bound.ChannelEnded += OnEnd;
            _burstActive = false;
            CancelCharge(); // another spell or a respawn: the old charge is over
        }

        private void OnTick(int damage) => ChannelTicked?.Invoke(ChannelCastId, damage);

        private void OnEnd(float seconds)
        {
            var id = ChannelCastId;
            IsChannelling = false;
            ChannelCastId = 0;
            ChannelEnded?.Invoke(id, seconds);
        }
    }
}

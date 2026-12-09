using System;
using UnityEngine;

namespace HexFall.Player.Server
{
    public enum CastRejection
    {
        // Accepted.
        None,
        UnknownSpell,
        Dead,
        WrongSpell,
        BadDirection,
        BadCharge,
        OriginTooFar,
        NotReady,
        // A shot request for a channel spell, or a channel request for any other spell.
        WrongPattern,
        // A follow-up burst shot that does not continue the running burst (another cast id, a skipped or repeated index).
        OutOfSequence,
        // A follow-up burst shot far off the burst's schedule.
        BadTiming,
        // The match has not started (it waits for players): nothing can be cast yet.
        MatchNotRunning,
    }

    // Tolerances of the cast check. The origin tolerance has to cover what the server cannot know exactly:
    // the owner moves its own body, so the server's copy of the muzzle is about one network trip old and
    // follows the animation only roughly; 2 m is generous for walking speed yet stops a cast from across
    // the arena. The cooldown slack covers jitter between the arrival time of this press and the earlier
    // one that started the cooldown.
    [Serializable]
    public sealed class CastValidationSettings
    {
        public float originToleranceMeters = 2f;
        public float directionLengthTolerance = 0.01f;
        public float cooldownSlackSeconds = 0.05f;
    }

    // Judges a cast request before the server simulates anything. Pure: it never changes the combatant.
    // `serverOrigin` is the cast origin the server derives from its own copy of the caster; `now` is the
    // server time the request arrived.
    public sealed class CastValidator
    {
        private readonly CastValidationSettings _settings;

        public CastValidator() : this(new CastValidationSettings()) { }

        public CastValidator(CastValidationSettings settings) => _settings = settings ?? throw new ArgumentNullException(nameof(settings));

        public CastRejection Validate(CastRequest request, ServerCombatant caster, Vector3 serverOrigin, float now)
        {
            var shape = ValidateShape(request, caster, serverOrigin);
            if (shape != CastRejection.None) return shape;
            if (!caster.Caster.IsReady(now + Mathf.Max(0f, _settings.cooldownSlackSeconds))) return CastRejection.NotReady;
            return CastRejection.None;
        }

        // Everything but the cooldown: who may cast what, aimed how, from where. A follow-up shot of a running
        // burst is judged by this alone (the cast already paid its cooldown).
        public CastRejection ValidateShape(CastRequest request, ServerCombatant caster, Vector3 serverOrigin)
        {
            if (caster == null) throw new ArgumentNullException(nameof(caster));
            if (!caster.IsAlive) return CastRejection.Dead;
            if (!caster.Registry.TryGet(request.Spell, out _)) return CastRejection.UnknownSpell;
            if (request.Spell != caster.HeldSpell) return CastRejection.WrongSpell;
            if (!IsUnit(request.Direction)) return CastRejection.BadDirection;
            if (float.IsNaN(request.Charge) || request.Charge < 0f || request.Charge > 1f) return CastRejection.BadCharge;
            if (!IsFinite(request.Origin) || (request.Origin - serverOrigin).magnitude > _settings.originToleranceMeters)
                return CastRejection.OriginTooFar;
            return CastRejection.None;
        }

        // Is this origin close enough to where the server has the caster? (A running channel re-sends it.)
        public bool OriginWithin(Vector3 origin, Vector3 serverOrigin) =>
            IsFinite(origin) && (origin - serverOrigin).magnitude <= _settings.originToleranceMeters;

        // A finite direction of unit length (within the tolerance).
        public bool IsUnitDirection(Vector3 direction) => IsUnit(direction);

        private bool IsUnit(Vector3 v)
        {
            if (!IsFinite(v)) return false;
            return Mathf.Abs(v.magnitude - 1f) <= _settings.directionLengthTolerance;
        }

        private static bool IsFinite(Vector3 v) =>
            !(float.IsNaN(v.x) || float.IsInfinity(v.x) || float.IsNaN(v.y) || float.IsInfinity(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.z));
    }
}

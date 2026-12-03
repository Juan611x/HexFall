namespace HexFall.Player.Server
{
    // Applies a server-confirmed hit to the combatant behind its target and returns the record as it goes on the
    // wire: the damage is what the target actually took after its shield, the result is the shield's grade.
    public static class HitResolution
    {
        // `target` is null for a hit on the world or on something that has no combatant: the record is unchanged
        // and nobody is hurt. `now` is the server time the hit reached the server.
        public static HitRecord Resolve(HitRecord record, ServerCombatant target, float now, out HitOutcome outcome)
        {
            if (record.HitsWorld || target == null)
            {
                outcome = new HitOutcome(ParryGrade.None, 0, 0, false);
                return record;
            }
            outcome = target.ResolveHit(record.Damage, now);
            return HitRecord.From(record.Attacker, record.Target, record.Spell, outcome, record.Point, record.Normal);
        }
    }
}

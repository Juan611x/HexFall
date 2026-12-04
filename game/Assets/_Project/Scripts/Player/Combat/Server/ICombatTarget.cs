namespace HexFall.Player.Server
{
    // Marks the hurtbox owner of a combatant the server can name in a hit: the collider a projectile or beam
    // struck is walked up to the nearest ICombatTarget. Anything that is not one is the world.
    public interface ICombatTarget
    {
        // The id the combatant has on the wire (ServerCombatant.Id, HitRecord.Attacker / Target).
        ulong CombatId { get; }
    }
}

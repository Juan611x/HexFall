using HexFall.Player.Server;

namespace HexFall.Net
{
    // One hit the server found for a cast, before it is broadcast. NetworkCombat raises HitDetected with it so the
    // next stage (hit resolution, U3) can apply the damage and fill the record with what the target actually
    // took; the record in this object is what goes to the clients afterwards.
    public sealed class ServerHit
    {
        public ServerHit(HitRecord record, ICombatTarget target, ushort castId, byte shotIndex)
        {
            Record = record;
            Target = target;
            CastId = castId;
            ShotIndex = shotIndex;
        }

        // What the target took after its shield, with the shield's grade (a hit on the world is left as it was).
        public HitRecord Record { get; set; }

        // What the hit did to the target's combatant; Eliminated is true on the hit that took the last health.
        public HitOutcome Outcome { get; set; }

        // The combatant that was struck; null for the world.
        public ICombatTarget Target { get; }

        public ushort CastId { get; }

        public byte ShotIndex { get; }
    }
}

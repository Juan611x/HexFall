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

        // Starts as the cast's full damage with no shield result (Result None); a handler may replace it.
        public HitRecord Record { get; set; }

        // The combatant that was struck; null for the world.
        public ICombatTarget Target { get; }

        public ushort CastId { get; }

        public byte ShotIndex { get; }
    }
}

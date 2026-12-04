namespace HexFall.Net
{
    // Which part of the cast pipeline runs on one instance of a player (see NetworkCombat).
    public readonly struct CombatRole
    {
        public CombatRole(bool relays, bool simulates, bool drawsReplicas, bool predictsOwnCast)
        {
            Relays = relays;
            Simulates = simulates;
            DrawsReplicas = drawsReplicas;
            PredictsOwnCast = predictsOwnCast;
        }

        // The owner's casts are sent to the server instead of dealing damage locally.
        public bool Relays { get; }

        // The server validates and simulates this player's casts. No input and no camera involved.
        public bool Simulates { get; }

        // This copy shows the casts other players make as cosmetic replicas.
        public bool DrawsReplicas { get; }

        // The owner plays its own cast at once (cosmetic bolt, beam) while the server decides.
        public bool PredictsOwnCast { get; }

        // Only the owner's combat aims with a camera; the server reads the aim from the request.
        public bool NeedsLocalCamera => Relays;
    }

    public static class CombatRoles
    {
        // Offline (not spawned) nothing is networked and PlayerCombat is the whole game.
        public static CombatRole Resolve(bool isSpawned, bool isServer, bool isClient, bool isOwner)
        {
            if (!isSpawned) return new CombatRole(false, false, false, false);
            return new CombatRole(
                relays: isOwner,
                simulates: isServer,
                drawsReplicas: isClient && !isOwner,
                predictsOwnCast: isOwner && isClient);
        }
    }
}

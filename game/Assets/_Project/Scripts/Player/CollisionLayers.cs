namespace HexFall.Player
{
    // Physics layers the player code relies on. PlayerBlocker holds invisible guard colliders that stop the
    // player's movement (walking, jumping, climbing) but are skipped by spell hits and aim rays.
    public static class CollisionLayers
    {
        public const int PlayerBlocker = 9;

        // Every layer a spell sweep, beam or aim ray can hit: everything except the player-only guards.
        public const int SpellHitMask = ~(1 << PlayerBlocker);
    }
}

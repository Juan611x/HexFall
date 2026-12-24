namespace HexFall.Player
{
    // The player's current effects level, from the shared sound settings.
    public static class EffectsVolume
    {
        public static float Current() => HexFall.World.SpatialSfx.EffectsLevel();
    }
}

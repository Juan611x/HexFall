namespace HexFall.Net
{
    // What the respawn circle spawner must do about a change.
    public enum RespawnCircleCue
    {
        None,
        // Place a circle at the spawn point and open it.
        Spawn,
        // Close the circle (it removes itself afterwards).
        Close,
    }

    // When a player's respawn circle appears and closes, decided from the replicated rising flag alone so every copy
    // (owner, host, remote) agrees. The spawn is deferred to the next frame: the rising flag and the spawn slot
    // are separate replicated values, and by the next frame both of the revive have been applied. A circle that
    // was told to close is no longer ours (it shrinks and removes itself), so the next rise gets a fresh one.
    public sealed class RespawnCircleCues
    {
        private bool _pending;

        // True while a circle opened for the current rise has not been closed.
        public bool Present { get; private set; }

        // Feeds the rising flag (also once for a copy that spawns while its player is already rising).
        public RespawnCircleCue SetRising(bool rising)
        {
            if (rising)
            {
                if (!Present) _pending = true;
                return RespawnCircleCue.None;
            }
            return Release();
        }

        // The next frame: spawns the circle a rise asked for.
        public RespawnCircleCue Frame()
        {
            if (!_pending) return RespawnCircleCue.None;
            _pending = false;
            Present = true;
            return RespawnCircleCue.Spawn;
        }

        // The rise ended, or the player went away: closes a present circle and forgets a waiting spawn.
        public RespawnCircleCue Release()
        {
            _pending = false;
            if (!Present) return RespawnCircleCue.None;
            Present = false;
            return RespawnCircleCue.Close;
        }
    }
}

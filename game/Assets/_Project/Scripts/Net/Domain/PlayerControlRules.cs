namespace HexFall.Net
{
    // Which player-side systems run on one instance of a player.
    public readonly struct PlayerControl
    {
        public PlayerControl(bool readsInput, bool simulatesMotor, bool drivesCamera)
        {
            ReadsInput = readsInput;
            SimulatesMotor = simulatesMotor;
            DrivesCamera = drivesCamera;
        }

        public bool ReadsInput { get; }
        public bool SimulatesMotor { get; }
        public bool DrivesCamera { get; }
    }

    // Offline (not spawned on a network) the player is a plain local player and keeps full control.
    // Once spawned, only the owner controls it; every other copy is passive and follows the network.
    public static class PlayerControlRules
    {
        public static PlayerControl Resolve(bool isSpawned, bool isOwner)
        {
            var local = !isSpawned || isOwner;
            return new PlayerControl(local, local, local);
        }

        // An instance that held control (and with it the cursor) and no longer reads input must give the
        // cursor back; a copy that never had control never touched it.
        public static bool ReleasesCursor(bool hadControl, PlayerControl next) => hadControl && !next.ReadsInput;
    }
}

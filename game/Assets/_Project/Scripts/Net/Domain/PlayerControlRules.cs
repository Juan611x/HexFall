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

        // Combat, spells, pickups, vitals, the HUD bindings and the owner's own feedback (sounds, the local
        // crosshair aim) belong to the player in front of this screen, which is the one that reads input.
        // Server-authoritative combat (T6) will drive what remote copies show; until then they stay passive.
        public bool RunsOwnerSystems => ReadsInput;

        // A copy that does not simulate shows what the owner published instead: the mirrored locomotion and
        // a hurtbox with the mirrored capsule.
        public bool MirrorsNetworkState => !SimulatesMotor;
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

        // Before spawn decides, an instance created while a network is running may be someone else's copy, so
        // it must not lock the cursor; one with no network running will never spawn and is a plain local player.
        public static bool ControlsCursorBeforeSpawn(bool networkActive) => !networkActive;

        // An instance that held control (and with it the cursor) and no longer reads input must give the
        // cursor back; a copy that never had control never touched it.
        public static bool ReleasesCursor(bool hadControl, PlayerControl next) => hadControl && !next.ReadsInput;

        // A discontinuous move is replicated as a teleport only by the owner of a spawned player that can
        // write the synced transform; other copies would interpolate across the jump.
        public static bool SyncsTeleport(bool isSpawned, bool isOwner, bool canCommit) => isSpawned && isOwner && canCommit;
    }
}

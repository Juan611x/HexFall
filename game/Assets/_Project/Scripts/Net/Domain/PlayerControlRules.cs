namespace HexFall.Net
{
    // Which player-side systems run on one instance of a player.
    public readonly struct PlayerControl
    {
        public PlayerControl(bool readsInput, bool simulatesMotor, bool drivesCamera)
            : this(readsInput, simulatesMotor, drivesCamera, readsInput, !simulatesMotor)
        {
        }

        public PlayerControl(bool readsInput, bool simulatesMotor, bool drivesCamera, bool runsOwnerSystems, bool mirrorsNetworkState)
        {
            ReadsInput = readsInput;
            SimulatesMotor = simulatesMotor;
            DrivesCamera = drivesCamera;
            RunsOwnerSystems = runsOwnerSystems;
            MirrorsNetworkState = mirrorsNetworkState;
        }

        public bool ReadsInput { get; }
        public bool SimulatesMotor { get; }
        public bool DrivesCamera { get; }

        // Combat, spells, pickups, vitals, the HUD bindings and the owner's own feedback (sounds, the local
        // crosshair aim) belong to the player in front of this screen, which is the one that reads input.
        // A dead owner keeps them (the HUD still shows its vitals) though it no longer reads input.
        public bool RunsOwnerSystems { get; }

        // A copy that does not simulate shows what the owner published instead: the mirrored locomotion and
        // a hurtbox with the mirrored capsule. A dead owner is not mirrored: it is still the one publishing.
        public bool MirrorsNetworkState { get; }
    }

    // Offline (not spawned on a network) the player is a plain local player and keeps full control.
    // Once spawned, only the owner controls it; every other copy is passive and follows the network.
    public static class PlayerControlRules
    {
        public static PlayerControl Resolve(bool isSpawned, bool isOwner, bool alive = true, bool rising = false)
        {
            var local = !isSpawned || isOwner;
            // Only the server says a spawned player died; offline there is nobody to say it.
            // A rising owner (just respawned, coming out of the circle) is held like a dead one: no input and no
            // motor, so it stays exactly where it was placed; it still drives the camera and runs its HUD.
            if (isSpawned && isOwner && (!alive || rising))
                return new PlayerControl(readsInput: false, simulatesMotor: false, drivesCamera: true, runsOwnerSystems: true, mirrorsNetworkState: false);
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

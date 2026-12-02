namespace HexFall.Player.Locomotion
{
    // What a remote copy of a player needs to show the owner's locomotion: the state, the values the
    // animator reads and the capsule height the body is heading for. The owner reads one from its machine;
    // a remote machine adopts it (LocomotionMachine.Mirror).
    public readonly struct LocomotionSnapshot
    {
        public LocomotionSnapshot(LocomotionStateId state, float planarSpeed, bool grounded, float lastLandingSpeed,
            float bodyHeight, bool climbOverPhase, bool climbOverDrop, bool landedFromClimbOver)
        {
            State = state;
            PlanarSpeed = planarSpeed;
            Grounded = grounded;
            LastLandingSpeed = lastLandingSpeed;
            BodyHeight = bodyHeight;
            ClimbOverPhase = climbOverPhase;
            ClimbOverDrop = climbOverDrop;
            LandedFromClimbOver = landedFromClimbOver;
        }

        public LocomotionStateId State { get; }
        public float PlanarSpeed { get; }
        public bool Grounded { get; }
        public float LastLandingSpeed { get; }
        public float BodyHeight { get; }
        public bool ClimbOverPhase { get; }
        public bool ClimbOverDrop { get; }
        public bool LandedFromClimbOver { get; }

        public static LocomotionSnapshot From(LocomotionMachine machine, bool grounded)
        {
            var context = machine.Context;
            return new LocomotionSnapshot(machine.Current, context.PlanarSpeed, grounded, context.LastLandingSpeed,
                context.BodyHeight, context.ClimbOverPhase, context.ClimbOverDrop, context.LandedFromClimbOver);
        }
    }
}

namespace HexFall.Player.Locomotion
{
    // What a downward cast from the body found: how far below the body the ground lies (along the cast)
    // and how steep it is, in degrees from horizontal.
    public readonly struct GroundSnapProbe
    {
        public static readonly GroundSnapProbe None = default;

        public readonly bool Hit;
        public readonly float Distance;
        public readonly float SlopeAngle;

        public GroundSnapProbe(float distance, float slopeAngle)
        {
            Hit = true;
            Distance = distance;
            SlopeAngle = slopeAngle;
        }
    }

    // Keeps a walking body on the ground over stairs and steep slopes. The grounded states only hold a
    // small downward speed, so on a descent steeper than that speed allows the body leaves the surface
    // between frames; after the move the motor probes down and this decides whether to pull the body onto
    // the ground it found. Pure: the motor supplies the facts and applies the returned drop.
    public static class GroundSnap
    {
        // Below this the body already touches the ground.
        private const float ContactEpsilon = 0.0005f;

        // Whether the tick left a grounded body off the ground in a way a snap may fix; the motor casts only then.
        public static bool IsCandidate(LocomotionStateId state, bool wasGroundedAtStart, bool groundedAfterMove, float verticalVelocity) =>
            (state == LocomotionStateId.Grounded || state == LocomotionStateId.Crouch || state == LocomotionStateId.Slide)
            && wasGroundedAtStart && !groundedAfterMove && verticalVelocity <= 0f;

        // Whether the snap move actually put the body on the ground (contact below, or the controller reports
        // grounded); only then does the tick count as grounded.
        public static bool Landed(bool contactBelow, bool controllerGrounded) => contactBelow || controllerGrounded;

        // The distance to move the body straight down, or 0 for no snap. Snaps only a body that
        // stood on the ground when the tick began, is in a grounded state after it (never Jump, Fall or
        // Climb, so a jump, a launch or a climb is never cancelled), is not rising and lost the ground
        // during the move; only onto walkable ground (slopeLimit) within maxDistance below.
        public static float Distance(LocomotionStateId state, bool wasGroundedAtStart, bool groundedAfterMove,
            float verticalVelocity, GroundSnapProbe probe, float maxDistance, float slopeLimit)
        {
            if (maxDistance <= 0f || !IsCandidate(state, wasGroundedAtStart, groundedAfterMove, verticalVelocity)) return 0f;
            if (!probe.Hit || probe.SlopeAngle > slopeLimit) return 0f;
            if (probe.Distance <= ContactEpsilon || probe.Distance > maxDistance) return 0f;
            return probe.Distance;
        }
    }
}

namespace HexFall.Player.Locomotion
{
    // What the animator bridge must do about a rise change.
    public enum RiseCue
    {
        None,
        // The rise began: cross-fade to the crouched Rise state.
        Crouch,
        // The crouched hold is over (or the rise ended early): cross-fade to standing.
        StandUp,
    }

    // The player's rise from the respawn circle as the animator sees it, free of Unity and Netcode so its timing
    // is testable. The wizard crouches while the circle grows (the hold), then cross-fades to standing over
    // DefaultStandUpFadeSeconds. Hold plus fade fit inside the server's rising window (RespawnRiseWindow), so the
    // player is already standing when control returns. Every copy of the player runs one, fed by the replicated
    // rising flag.
    public sealed class RiseAnimation
    {
        // The circle grows for 0.5 s (RespawnCircleVfx default): the player stays crouched meanwhile.
        public const float DefaultHoldSeconds = 0.5f;

        // Cross-fade from the crouch to the idle stance. Long on purpose: the pose blend is what reads as
        // standing up. With the hold it ends 0.1 s before the 1.5 s rising window, which absorbs the late start
        // of a remote copy.
        public const float DefaultStandUpFadeSeconds = 0.9f;

        // Clamps the tunables so hold plus fade never outlast the rising window: negatives become 0, the hold is
        // kept (it is timed to the circle growing) up to the window, and the fade gives way to what is left.
        public static void Fit(float holdSeconds, float fadeSeconds, float windowSeconds, out float hold, out float fade)
        {
            var window = windowSeconds < 0f ? 0f : windowSeconds;
            hold = Clamp(holdSeconds, window);
            fade = Clamp(fadeSeconds, window - hold);
        }

        private static float Clamp(float value, float max) => value < 0f ? 0f : (value > max ? max : value);

        private readonly float _holdSeconds;
        private float _heldFor;

        public RiseAnimation(float holdSeconds = DefaultHoldSeconds)
        {
            _holdSeconds = holdSeconds < 0f ? 0f : holdSeconds;
        }

        // True from the start of the rise until the server ends it; locomotion changes are held back meanwhile.
        public bool Active { get; private set; }

        // True while the crouch is held, i.e. the Rise state must be shown.
        public bool Crouched { get; private set; }

        // Feeds the replicated rising flag. Returns the cue the change calls for.
        public RiseCue SetRising(bool rising)
        {
            if (rising == Active) return RiseCue.None;
            Active = rising;
            if (rising)
            {
                _heldFor = 0f;
                Crouched = true;
                return RiseCue.Crouch;
            }

            var wasCrouched = Crouched;
            Crouched = false;
            return wasCrouched ? RiseCue.StandUp : RiseCue.None;
        }

        // Advances the hold. Time that passes outside a rise, or goes backwards, counts for nothing.
        public RiseCue Tick(float deltaTime)
        {
            if (!Crouched) return RiseCue.None;
            if (deltaTime > 0f) _heldFor += deltaTime;
            if (_heldFor < _holdSeconds) return RiseCue.None;
            Crouched = false;
            return RiseCue.StandUp;
        }
    }
}

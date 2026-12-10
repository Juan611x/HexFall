namespace HexFall.Player.Locomotion
{
    // The wizard materializes from the respawn circle bottom-up: pixels above a cut line are hidden, a thin bright
    // edge glows on the line, and the line travels from just below the feet to just above the head over the rise.
    // This is the clock-free model of that line. Heights are relative to the wizard's feet; the renderer adds the
    // feet's world height. Every copy of the player runs one, fed by the replicated rising flag.
    public sealed class RiseDissolve
    {
        // The wizard is 1.8 m tall.
        public const float BodyHeight = 1.8f;

        // Thickness of the glowing band under the cut line; the shader's edge width is set to this.
        public const float EdgeWidth = 0.08f;

        // How far the line starts below the feet, and how far above the head its band ends.
        public const float FeetMargin = 0.05f;
        public const float HeadMargin = 0.05f;

        // A cut line far above any body: nothing is hidden and no edge shows (the shader's default).
        public const float Visible = 10000f;

        // The hold plus the stand-up fade of the rise animation, fitted inside the server's rising window the
        // same way the animator bridge does, so the body is whole when the wizard is standing.
        public static float DefaultSeconds
        {
            get
            {
                RiseAnimation.Fit(RiseAnimation.DefaultHoldSeconds, RiseAnimation.DefaultStandUpFadeSeconds,
                    Server.RespawnRiseWindow.DefaultSeconds, out var hold, out var fade);
                return hold + fade;
            }
        }

        // Cut height above the feet for a rise progress of 0..1. Before the start it stays below the feet; from 1
        // on (or for an invalid progress) the whole body shows.
        public static float CutHeight(float progress)
        {
            if (float.IsNaN(progress) || progress >= 1f) return Visible;
            var p = progress < 0f ? 0f : progress;
            var start = -FeetMargin;
            var end = BodyHeight + HeadMargin + EdgeWidth;
            return start + (end - start) * p;
        }

        private readonly float _duration;
        private float _elapsed;

        // A non-positive or invalid duration never hides the body.
        public RiseDissolve(float durationSeconds = -1f)
        {
            _duration = durationSeconds > 0f ? durationSeconds : 0f;
        }

        // True from the start of the rise until the server ends it.
        public bool Active { get; private set; }

        public float Progress => !Active || _duration <= 0f ? (Active ? 1f : 0f) : (_elapsed >= _duration ? 1f : _elapsed / _duration);

        // The cut height above the feet now.
        public float Cut => Active && _duration > 0f ? CutHeight(Progress) : Visible;

        // Feeds the replicated rising flag; a repeated value changes nothing, a new rise starts from the bottom.
        public void SetRising(bool rising)
        {
            if (rising == Active) return;
            Active = rising;
            _elapsed = 0f;
        }

        // Advances the rise. Time that passes outside a rise, or goes backwards, counts for nothing.
        public void Tick(float deltaTime)
        {
            if (Active && deltaTime > 0f) _elapsed += deltaTime;
        }
    }
}

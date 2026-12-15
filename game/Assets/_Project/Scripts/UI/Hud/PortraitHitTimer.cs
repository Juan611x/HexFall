namespace HexFall.UI
{
    public enum PortraitPose
    {
        Idle,
        Hit,
    }

    // Decides which portrait pose to show: Hit for a short time after each health drop, Idle otherwise.
    // Pure on purpose: the caller owns the clock, so the timing is testable without Unity's time.
    public sealed class PortraitHitTimer
    {
        public const float DefaultDuration = 0.75f;

        private readonly float _duration;
        private bool _seen;
        private int _lastHealth;
        private float _hitUntil = float.NegativeInfinity;

        public PortraitHitTimer(float duration = DefaultDuration)
        {
            _duration = duration;
        }

        // Feeds the latest health. The first value only sets the baseline; a later lower value is a hit
        // that restarts the pose and returns true; heals and equal values never are.
        public bool Observe(int health, float now)
        {
            var hit = _seen && health < _lastHealth;
            if (hit) _hitUntil = now + _duration;
            _lastHealth = health;
            _seen = true;
            return hit;
        }

        // Forgets the baseline and any running hit; the next observation starts over.
        public void Reset()
        {
            _seen = false;
            _hitUntil = float.NegativeInfinity;
        }

        public PortraitPose PoseAt(float now) => now < _hitUntil ? PortraitPose.Hit : PortraitPose.Idle;
    }
}

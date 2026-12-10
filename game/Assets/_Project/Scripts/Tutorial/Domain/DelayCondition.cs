using System;

namespace HexFall.Tutorial
{
    // Read-only step: met once enough time has passed since the step started.
    public sealed class DelayCondition : ITutorialCondition
    {
        private readonly float _seconds;
        private float _elapsed;

        public DelayCondition(float seconds)
        {
            if (seconds < 0f) throw new ArgumentException("Seconds must not be negative.", nameof(seconds));
            _seconds = seconds;
        }

        public bool IsMet => _elapsed >= _seconds;
        public float Progress => _seconds <= 0f ? 1f : Math.Min(_elapsed / _seconds, 1f);

        public void OnSignal(TutorialSignal signal) { }

        public void Tick(float deltaSeconds) => _elapsed += deltaSeconds;

        public void Reset() => _elapsed = 0f;
    }
}

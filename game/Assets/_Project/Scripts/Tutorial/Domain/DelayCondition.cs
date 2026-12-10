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
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0f)
                throw new ArgumentException("Seconds must be finite and not negative.", nameof(seconds));
            _seconds = seconds;
        }

        public bool IsMet => _elapsed >= _seconds;
        public float Progress => _seconds <= 0f ? 1f : Math.Min(_elapsed / _seconds, 1f);

        public void OnSignal(TutorialSignal signal) { }

        public void Tick(float deltaSeconds)
        {
            if (!(deltaSeconds >= 0f) || float.IsInfinity(deltaSeconds)) return;
            _elapsed += deltaSeconds;
        }

        public void Reset() => _elapsed = 0f;
    }
}

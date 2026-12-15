using System;

namespace HexFall.Tutorial
{
    // Met once the amounts of matching signals add up to the required total ("jump once", "move 3 m").
    public sealed class SignalCondition : ITutorialCondition
    {
        private readonly string _id;
        private readonly float _required;
        private float _accumulated;

        public SignalCondition(string id, float required = 1f)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Signal id is required.", nameof(id));
            if (required <= 0f) throw new ArgumentException("Required amount must be positive.", nameof(required));
            _id = id;
            _required = required;
        }

        public bool IsMet => _accumulated >= _required;
        public float Progress => Math.Min(_accumulated / _required, 1f);

        public void OnSignal(TutorialSignal signal)
        {
            // NaN, infinite and negative amounts would corrupt the total, so they are dropped.
            if (!(signal.Amount >= 0f) || float.IsInfinity(signal.Amount)) return;
            if (string.Equals(signal.Id, _id, StringComparison.Ordinal)) _accumulated += signal.Amount;
        }

        public void Tick(float deltaSeconds) { }

        public void Reset() => _accumulated = 0f;
    }
}

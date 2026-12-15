using System;
using System.Collections.Generic;

namespace HexFall.Tutorial
{
    // Met once the amounts of matching signals add up to the required total ("jump once", "move 3 m").
    // Several ids may feed the same total ("climb up" or "climb over").
    public sealed class SignalCondition : ITutorialCondition
    {
        private readonly string[] _ids;
        private readonly float _required;
        private float _accumulated;

        public SignalCondition(string id, float required = 1f)
            : this(new[] { id }, required, nameof(id))
        {
        }

        public SignalCondition(IReadOnlyList<string> ids, float required)
            : this(ids, required, nameof(ids))
        {
        }

        private SignalCondition(IReadOnlyList<string> ids, float required, string idsParam)
        {
            if (ids == null) throw new ArgumentNullException(idsParam);
            if (ids.Count == 0) throw new ArgumentException("At least one signal id is required.", idsParam);
            if (required <= 0f) throw new ArgumentException("Required amount must be positive.", nameof(required));
            _ids = new string[ids.Count];
            for (var i = 0; i < _ids.Length; i++)
            {
                if (string.IsNullOrEmpty(ids[i])) throw new ArgumentException("Signal id is required.", idsParam);
                _ids[i] = ids[i];
            }

            _required = required;
        }

        public IReadOnlyList<string> SignalIds => _ids;
        public float Required => _required;

        // Capped at Required so a readout never shows "11 / 10".
        public float Accumulated => Math.Min(_accumulated, _required);

        public bool IsMet => _accumulated >= _required;
        public float Progress => Math.Min(_accumulated / _required, 1f);

        public void OnSignal(TutorialSignal signal)
        {
            // NaN, infinite and negative amounts would corrupt the total, so they are dropped.
            if (!(signal.Amount >= 0f) || float.IsInfinity(signal.Amount)) return;
            if (Accepts(signal.Id)) _accumulated += signal.Amount;
        }

        public void Tick(float deltaSeconds) { }

        public void Reset() => _accumulated = 0f;

        private bool Accepts(string id)
        {
            foreach (var accepted in _ids)
                if (string.Equals(id, accepted, StringComparison.Ordinal)) return true;
            return false;
        }
    }
}

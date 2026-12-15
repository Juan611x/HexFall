using System;
using System.Collections.Generic;

namespace HexFall.Tutorial
{
    // Met once every objective is met, in any order; each objective ticks on its own signal.
    public sealed class AllOfCondition : ITutorialCondition
    {
        private readonly ITutorialCondition[] _objectives;

        public AllOfCondition(IReadOnlyList<ITutorialCondition> objectives)
        {
            if (objectives == null) throw new ArgumentNullException(nameof(objectives));
            if (objectives.Count == 0) throw new ArgumentException("At least one objective is required.", nameof(objectives));
            _objectives = new ITutorialCondition[objectives.Count];
            for (var i = 0; i < _objectives.Length; i++)
                _objectives[i] = objectives[i] ?? throw new ArgumentException("Objectives must not contain null.", nameof(objectives));
        }

        public IReadOnlyList<ITutorialCondition> Objectives => _objectives;

        public bool IsMet
        {
            get
            {
                foreach (var objective in _objectives)
                    if (!objective.IsMet) return false;
                return true;
            }
        }

        public float Progress
        {
            get
            {
                var sum = 0f;
                foreach (var objective in _objectives) sum += objective.Progress;
                return sum / _objectives.Length;
            }
        }

        // A met objective is not fed again, so it stays met (a delay never keeps counting past its end).
        public void OnSignal(TutorialSignal signal)
        {
            foreach (var objective in _objectives)
                if (!objective.IsMet) objective.OnSignal(signal);
        }

        public void Tick(float deltaSeconds)
        {
            foreach (var objective in _objectives)
                if (!objective.IsMet) objective.Tick(deltaSeconds);
        }

        public void Reset()
        {
            foreach (var objective in _objectives) objective.Reset();
        }
    }
}

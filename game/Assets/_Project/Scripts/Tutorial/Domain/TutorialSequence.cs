using System;
using System.Collections.Generic;

namespace HexFall.Tutorial
{
    // Runs steps in order; only the current step hears signals and ticks.
    public sealed class TutorialSequence : ITutorialSignalSink
    {
        private readonly TutorialStep[] _steps;
        private int _index = -1;
        private bool _finished;

        public TutorialSequence(IReadOnlyList<TutorialStep> steps)
        {
            if (steps == null) throw new ArgumentNullException(nameof(steps));
            if (steps.Count == 0) throw new ArgumentException("At least one step is required.", nameof(steps));
            _steps = new TutorialStep[steps.Count];
            for (var i = 0; i < _steps.Length; i++)
                _steps[i] = steps[i] ?? throw new ArgumentException("Steps must not contain null.", nameof(steps));
        }

        public event Action<TutorialStep> StepStarted;
        public event Action<TutorialStep> StepCompleted;
        public event Action Finished;

        public TutorialStep Current => IsRunning ? _steps[_index] : null;
        public int CurrentIndex => _index;
        public bool IsRunning => _index >= 0 && !_finished;
        public bool IsFinished => _finished;

        public void Start()
        {
            if (IsRunning) return;
            foreach (var step in _steps) step.Condition.Reset();
            _finished = false;
            _index = 0;
            StepStarted?.Invoke(_steps[0]);
            AdvanceWhileMet();
        }

        public void Raise(TutorialSignal signal)
        {
            if (!IsRunning) return;
            _steps[_index].Condition.OnSignal(signal);
            AdvanceWhileMet();
        }

        public void Tick(float deltaSeconds)
        {
            if (!IsRunning) return;
            _steps[_index].Condition.Tick(deltaSeconds);
            AdvanceWhileMet();
        }

        // A loop, not recursion: a next step that is already met on start completes in the same call.
        private void AdvanceWhileMet()
        {
            while (IsRunning && _steps[_index].Condition.IsMet)
            {
                StepCompleted?.Invoke(_steps[_index]);
                if (_index == _steps.Length - 1)
                {
                    _finished = true;
                    Finished?.Invoke();
                    return;
                }

                _index++;
                StepStarted?.Invoke(_steps[_index]);
            }
        }
    }
}

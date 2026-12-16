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
        private bool _dispatching;
        private bool _restartPending;
        private bool _waiting;
        private float _waitRemaining;
        private readonly Queue<Input> _pending = new Queue<Input>();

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
        public int StepCount => _steps.Length;

        public TutorialStep StepAt(int index)
        {
            if (index < 0 || index >= _steps.Length) throw new ArgumentOutOfRangeException(nameof(index));
            return _steps[index];
        }

        public bool IsRunning => _index >= 0 && !_finished;
        public bool IsFinished => _finished;

        // True while the completed current step waits out its end delay before the next step starts.
        public bool IsWaiting => _waiting;

        // Called from a handler while the sequence is not running (e.g. Finished), the restart is deferred
        // until the current dispatch ends; while running it is a no-op.
        public void Start()
        {
            if (IsRunning) return;
            if (_dispatching)
            {
                _restartPending = true;
                return;
            }

            do
            {
                BeginRun();
            } while (TakeRestart());
        }

        private void BeginRun()
        {
            foreach (var step in _steps) step.Condition.Reset();
            _finished = false;
            _waiting = false;
            _waitRemaining = 0f;
            _index = 0;
            _pending.Clear();
            _restartPending = false;
            _dispatching = true;
            var completed = false;
            try
            {
                StepStarted?.Invoke(_steps[0]);
                AdvanceWhileMet();
                DrainPending();
                completed = true;
            }
            finally
            {
                _dispatching = false;
                _pending.Clear();
                if (!completed) _restartPending = false;
            }
        }

        // A restart requested during a dispatch that ended normally; an exception discards it.
        private bool TakeRestart()
        {
            var restart = _restartPending && !IsRunning;
            _restartPending = false;
            return restart;
        }

        public void Raise(TutorialSignal signal) => Submit(new Input(signal, 0f, true));

        public void Tick(float deltaSeconds) => Submit(new Input(default, deltaSeconds, false));

        // Calls made from inside an event handler are queued, so a step never completes twice or gets skipped.
        private void Submit(Input input)
        {
            if (_dispatching)
            {
                _pending.Enqueue(input);
                return;
            }

            if (!IsRunning) return;
            _dispatching = true;
            var completed = false;
            try
            {
                Apply(input);
                AdvanceWhileMet();
                DrainPending();
                completed = true;
            }
            finally
            {
                _dispatching = false;
                _pending.Clear();
                if (!completed) _restartPending = false;
            }

            if (TakeRestart()) Start();
        }

        private void DrainPending()
        {
            while (_pending.Count > 0)
            {
                var input = _pending.Dequeue();
                if (!IsRunning) continue;
                Apply(input);
                AdvanceWhileMet();
            }
        }

        private void Apply(Input input)
        {
            if (_waiting)
            {
                if (!input.IsSignal && input.DeltaSeconds > 0f) _waitRemaining -= input.DeltaSeconds;
                return;
            }

            var condition = _steps[_index].Condition;
            if (input.IsSignal) condition.OnSignal(input.Signal);
            else condition.Tick(input.DeltaSeconds);
        }

        private readonly struct Input
        {
            public Input(TutorialSignal signal, float deltaSeconds, bool isSignal)
            {
                Signal = signal;
                DeltaSeconds = deltaSeconds;
                IsSignal = isSignal;
            }

            public TutorialSignal Signal { get; }
            public float DeltaSeconds { get; }
            public bool IsSignal { get; }
        }

        // A loop, not recursion: a next step that is already met on start completes in the same call.
        // A completed step with an end delay holds here until its wait is ticked away.
        private void AdvanceWhileMet()
        {
            while (IsRunning)
            {
                if (_waiting)
                {
                    if (_waitRemaining > 0f) return;
                    _waiting = false;
                    MoveToNext();
                    continue;
                }

                if (!_steps[_index].Condition.IsMet) return;
                StepCompleted?.Invoke(_steps[_index]);
                var delay = _steps[_index].EndDelaySeconds;
                if (delay > 0f)
                {
                    _waiting = true;
                    _waitRemaining = delay;
                    return;
                }

                MoveToNext();
            }
        }

        // Starts the step after the current one, or finishes when the current one was the last.
        private void MoveToNext()
        {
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

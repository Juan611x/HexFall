using System;
using HexFall.UI;

namespace HexFall.Tutorial.Runtime
{
    // Shows the sequence on the HUD panel: the current step's message and progress, then a completion
    // message. Bind before Start so the first step is shown. Never restarts the sequence.
    public sealed class TutorialPanelPresenter : IDisposable
    {
        private readonly TutorialSequence _sequence;
        private readonly ITutorialPanelView _view;
        private readonly string _completionMessage;
        private bool _disposed;

        public TutorialPanelPresenter(TutorialSequence sequence, ITutorialPanelView view, string completionMessage)
        {
            _sequence = sequence ?? throw new ArgumentNullException(nameof(sequence));
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _completionMessage = completionMessage ?? string.Empty;
            _sequence.StepStarted += OnStepStarted;
            _sequence.Finished += OnFinished;
            Refresh();
        }

        // Advances the sequence by deltaSeconds, then shows where it stands.
        public void Tick(float deltaSeconds)
        {
            if (_disposed) return;
            _sequence.Tick(deltaSeconds);
            Refresh();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _sequence.StepStarted -= OnStepStarted;
            _sequence.Finished -= OnFinished;
            _view.Hide();
        }

        private void OnStepStarted(TutorialStep step) => Refresh();

        private void OnFinished() => Refresh();

        private void Refresh()
        {
            if (_disposed) return;
            if (_sequence.IsRunning)
                _view.Show(_sequence.Current.Message, _sequence.Current.Condition.Progress);
            else if (_sequence.IsFinished)
            {
                if (_completionMessage.Length == 0) _view.Hide();
                else _view.Show(_completionMessage, 1f);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using HexFall.UI;

namespace HexFall.Tutorial.Runtime
{
    // Shows the sequence on the HUD card: the current step, a short done card after each counted step, then the
    // completion card. Bind before Start so the first step is shown. Never restarts the sequence.
    public sealed class TutorialCardPresenter : IDisposable
    {
        private readonly TutorialSequence _sequence;
        private readonly IReadOnlyList<TutorialStepEntry> _entries;
        private readonly ITutorialCardView _view;
        private readonly string _completionTitle;
        private readonly string _completionMessage;
        private readonly float _doneHoldSeconds;
        private TutorialCardModel _doneCard;
        private float _holdRemaining;
        private bool _disposed;

        public TutorialCardPresenter(TutorialSequence sequence, IReadOnlyList<TutorialStepEntry> entries, ITutorialCardView view,
            string completionTitle, string completionMessage, float doneHoldSeconds = 0.5f)
        {
            _sequence = sequence ?? throw new ArgumentNullException(nameof(sequence));
            _entries = entries ?? throw new ArgumentNullException(nameof(entries));
            _view = view ?? throw new ArgumentNullException(nameof(view));
            if (entries.Count != sequence.StepCount)
                throw new ArgumentException("Entries must match the sequence's steps one to one.", nameof(entries));
            _completionTitle = completionTitle ?? string.Empty;
            _completionMessage = completionMessage ?? string.Empty;
            _doneHoldSeconds = Math.Max(0f, doneHoldSeconds);
            _sequence.StepCompleted += OnStepCompleted;
            _sequence.StepStarted += OnStepStarted;
            _sequence.Finished += OnFinished;
            Refresh();
        }

        // Runs down the done hold, advances the sequence by deltaSeconds, then shows where it stands. The hold is
        // spent before the sequence ticks so a completion made by that tick still gets its full hold.
        public void Tick(float deltaSeconds)
        {
            if (_disposed) return;
            if (_holdRemaining > 0f && deltaSeconds > 0f) _holdRemaining -= deltaSeconds;
            _sequence.Tick(deltaSeconds);
            Refresh();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _sequence.StepCompleted -= OnStepCompleted;
            _sequence.StepStarted -= OnStepStarted;
            _sequence.Finished -= OnFinished;
            _view.HideCard();
        }

        // Info cards end quietly; a counted card is held on its done card, restarting any hold still running.
        private void OnStepCompleted(TutorialStep step)
        {
            // Only the last step of a card ends it; the steps before it hand over to the next entry's card.
            var index = IndexOf(step);
            var counted = index >= 0 && TutorialCardBuilder.CardEnd(_entries, index) == index && TutorialCardBuilder.IsCardCounted(_entries, index);
            if (counted)
            {
                _doneCard = TutorialCardBuilder.DoneCard(_entries, _sequence, index);
                _holdRemaining = _doneHoldSeconds;
            }

            if (step.EndDelaySeconds <= 0f) return;
            // A step with an end delay raises no StepStarted next, so show its card now; IsWaiting is not set yet.
            // An older done card must not linger over a step that has no done card of its own.
            if (!counted) _doneCard = null;
            Refresh(true);
        }

        private void OnStepStarted(TutorialStep step) => Refresh();

        private void OnFinished() => Refresh();

        private void Refresh(bool completingWithDelay = false)
        {
            if (_disposed) return;
            // While the sequence waits out an end delay the completed step's card stays up, never the next one.
            if ((_holdRemaining > 0f || completingWithDelay || _sequence.IsWaiting) && _doneCard != null)
            {
                _view.ShowCard(_doneCard);
                return;
            }

            _doneCard = null;
            if (_sequence.IsRunning)
                _view.ShowCard(TutorialCardBuilder.StepCard(_entries, _sequence, _sequence.CurrentIndex));
            else if (_sequence.IsFinished)
            {
                if (_completionTitle.Length == 0 && _completionMessage.Length == 0) _view.HideCard();
                else _view.ShowCard(TutorialCardBuilder.CompleteCard(_entries, _completionTitle, _completionMessage));
            }
        }

        private int IndexOf(TutorialStep step)
        {
            for (var i = 0; i < _sequence.StepCount; i++)
                if (ReferenceEquals(_sequence.StepAt(i), step)) return i;
            return -1;
        }
    }
}

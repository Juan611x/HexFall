using System;
using System.Collections.Generic;

namespace HexFall.Tutorial.Runtime
{
    // Runs the enter actions ("verb:arg") of every step that starts, through the handler registered for the verb.
    // Create it and register the handlers before the sequence starts: Start raises the first step. A bad action
    // is reported through the warning callback and never breaks the sequence.
    public sealed class TutorialActionDispatcher : IDisposable
    {
        private const char ArgumentSeparator = ':';

        private readonly TutorialSequence _sequence;
        private readonly Action<string> _warn;
        private readonly Dictionary<string, Action<string>> _handlers = new Dictionary<string, Action<string>>();
        private bool _disposed;

        public TutorialActionDispatcher(TutorialSequence sequence, Action<string> warn)
        {
            _sequence = sequence ?? throw new ArgumentNullException(nameof(sequence));
            _warn = warn ?? throw new ArgumentNullException(nameof(warn));
            _sequence.StepStarted += OnStepStarted;
        }

        // The last handler registered for a verb wins.
        public void Register(string verb, Action<string> handler)
        {
            if (string.IsNullOrWhiteSpace(verb)) throw new ArgumentException("Verb is required.", nameof(verb));
            _handlers[verb.Trim()] = handler ?? throw new ArgumentNullException(nameof(handler));
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _sequence.StepStarted -= OnStepStarted;
        }

        private void OnStepStarted(TutorialStep step)
        {
            foreach (var action in step.EnterActions) Run(step, action);
        }

        private void Run(TutorialStep step, string action)
        {
            if (string.IsNullOrWhiteSpace(action)) return;
            var split = action.IndexOf(ArgumentSeparator);
            var verb = (split < 0 ? action : action.Substring(0, split)).Trim();
            var argument = split < 0 ? string.Empty : action.Substring(split + 1).Trim();
            if (!_handlers.TryGetValue(verb, out var handler))
            {
                Warn(step, action, "unknown verb '" + verb + "'");
                return;
            }

            try
            {
                handler(argument);
            }
            catch (Exception exception)
            {
                Warn(step, action, exception.Message);
            }
        }

        private void Warn(TutorialStep step, string action, string reason)
        {
            try
            {
                _warn("Tutorial step '" + step.Id + "': action '" + action + "' failed: " + reason);
            }
            catch (Exception)
            {
                // A failing warning sink must not break the sequence either.
            }
        }
    }
}

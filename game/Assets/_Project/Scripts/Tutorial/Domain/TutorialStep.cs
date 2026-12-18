using System;
using System.Collections.Generic;

namespace HexFall.Tutorial
{
    public sealed class TutorialStep
    {
        public string Id { get; }
        public string Message { get; }
        public ITutorialCondition Condition { get; }

        // Environment actions ('verb:arg' ids) run when the step starts, in order. Never null.
        public IReadOnlyList<string> EnterActions { get; }

        // Seconds of ticked time to wait after the step completes before the next step starts. Never negative.
        public float EndDelaySeconds { get; }

        public TutorialStep(string id, string message, ITutorialCondition condition, IEnumerable<string> enterActions = null,
            float endDelaySeconds = 0f)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Step id is required.", nameof(id));
            Id = id;
            Message = message ?? throw new ArgumentNullException(nameof(message));
            Condition = condition ?? throw new ArgumentNullException(nameof(condition));
            EnterActions = Clean(enterActions);
            EndDelaySeconds = float.IsNaN(endDelaySeconds) || float.IsInfinity(endDelaySeconds) || endDelaySeconds < 0f ? 0f : endDelaySeconds;
        }

        // Null and blank actions are dropped: they cannot name a verb.
        private static string[] Clean(IEnumerable<string> actions)
        {
            if (actions == null) return Array.Empty<string>();
            var kept = new List<string>();
            foreach (var action in actions)
                if (!string.IsNullOrWhiteSpace(action)) kept.Add(action);
            return kept.ToArray();
        }
    }
}

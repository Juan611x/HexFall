using System;
using System.Collections.Generic;

namespace HexFall.Tutorial.Runtime
{
    // Turns authored entries into domain steps; invalid values are rejected by the domain constructors.
    public static class TutorialStepMapper
    {
        private const char IdSeparator = '|';

        // "climb_up|climb_over" -> two ids; parts are trimmed and empty parts dropped. Null or empty gives none.
        // False for a null, empty or whitespace-only id: such an entry is a delay step. A lone separator still counts as a signal id and is rejected by the domain.
        public static bool HasSignal(string signalId) => !string.IsNullOrWhiteSpace(signalId);

        public static IReadOnlyList<string> ParseSignalIds(string signalId)
        {
            var ids = new List<string>();
            if (string.IsNullOrEmpty(signalId)) return ids;
            foreach (var part in signalId.Split(IdSeparator))
            {
                var id = part.Trim();
                if (id.Length > 0) ids.Add(id);
            }

            return ids;
        }

        public static IReadOnlyList<TutorialStep> ToSteps(IReadOnlyList<TutorialStepEntry> entries)
        {
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            var steps = new TutorialStep[entries.Count];
            for (var i = 0; i < steps.Length; i++)
            {
                var entry = entries[i] ?? throw new ArgumentException("Entries must not contain null.", nameof(entries));
                steps[i] = new TutorialStep(entry.id, entry.message ?? string.Empty, ToCondition(entry), ToActions(entry), entry.endDelaySeconds);
            }

            return steps;
        }

        // Trimmed, non-empty actions in authored order.
        private static IReadOnlyList<string> ToActions(TutorialStepEntry entry)
        {
            var actions = new List<string>();
            if (entry.enterActions == null) return actions;
            foreach (var action in entry.enterActions)
            {
                var trimmed = action?.Trim();
                if (!string.IsNullOrEmpty(trimmed)) actions.Add(trimmed);
            }

            return actions;
        }

        // Objectives win over a signal, which wins over the delay.
        private static ITutorialCondition ToCondition(TutorialStepEntry entry)
        {
            if (entry.objectives != null && entry.objectives.Count > 0)
            {
                var objectives = new ITutorialCondition[entry.objectives.Count];
                for (var i = 0; i < objectives.Length; i++)
                {
                    var objective = entry.objectives[i]
                        ?? throw new ArgumentException("Objectives must not contain null.", nameof(entry));
                    objectives[i] = ToSignal(objective.signalId, objective.requiredAmount);
                }

                return new AllOfCondition(objectives);
            }

            return !HasSignal(entry.signalId)
                ? new DelayCondition(entry.delaySeconds)
                : ToSignal(entry.signalId, entry.requiredAmount);
        }

        private static SignalCondition ToSignal(string signalId, float required) =>
            new SignalCondition(ParseSignalIds(signalId), required);
    }
}

using System;
using System.Collections.Generic;

namespace HexFall.Tutorial.Runtime
{
    // Turns authored entries into domain steps; invalid values are rejected by the domain constructors.
    public static class TutorialStepMapper
    {
        public static IReadOnlyList<TutorialStep> ToSteps(IReadOnlyList<TutorialStepEntry> entries)
        {
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            var steps = new TutorialStep[entries.Count];
            for (var i = 0; i < steps.Length; i++)
            {
                var entry = entries[i] ?? throw new ArgumentException("Entries must not contain null.", nameof(entries));
                ITutorialCondition condition = string.IsNullOrEmpty(entry.signalId)
                    ? new DelayCondition(entry.delaySeconds)
                    : new SignalCondition(entry.signalId, entry.requiredAmount);
                steps[i] = new TutorialStep(entry.id, entry.message ?? string.Empty, condition);
            }

            return steps;
        }
    }
}

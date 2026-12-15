using System;
using System.Collections.Generic;
using System.Globalization;
using HexFall.UI;

namespace HexFall.Tutorial.Runtime
{
    // Builds the HUD card for a step from its authored entry and the live state of its condition. Counted steps
    // (a signal or objectives) number the tutorial "k / N"; info steps (a delay) read "Intro" and do not count.
    public static class TutorialCardBuilder
    {
        private const string Eyebrow = "Tutorial";
        private const string DoneEyebrow = "Done";
        private const string IntroCounter = "Intro";

        public static int CountedSteps(IReadOnlyList<TutorialStepEntry> entries)
        {
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            var count = 0;
            foreach (var entry in entries)
                if (IsCounted(entry)) count++;
            return count;
        }

        // The card of the step at index while it is in progress.
        public static TutorialCardModel StepCard(IReadOnlyList<TutorialStepEntry> entries, TutorialSequence sequence, int index) =>
            Build(entries, sequence, index, false);

        // The card of a step that has just been completed: the same card in the done state, pips advanced.
        public static TutorialCardModel DoneCard(IReadOnlyList<TutorialStepEntry> entries, TutorialSequence sequence, int index) =>
            Build(entries, sequence, index, true);

        // The closing card: a check, every pip done and no step in progress.
        public static TutorialCardModel CompleteCard(IReadOnlyList<TutorialStepEntry> entries, string title, string message)
        {
            var counted = CountedSteps(entries);
            return new TutorialCardModel
            {
                State = TutorialCardState.Complete,
                Eyebrow = Eyebrow,
                Counter = Counter(counted, counted),
                Title = title ?? string.Empty,
                Message = message ?? string.Empty,
                Picture = TutorialPicture.Check,
                PipCount = counted,
                PipsDone = counted,
                PipCurrent = -1,
            };
        }

        private static TutorialCardModel Build(IReadOnlyList<TutorialStepEntry> entries, TutorialSequence sequence, int index, bool done)
        {
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            if (sequence == null) throw new ArgumentNullException(nameof(sequence));
            if (index < 0 || index >= entries.Count) throw new ArgumentOutOfRangeException(nameof(index));

            var entry = entries[index];
            var condition = sequence.StepAt(index).Condition;
            var counted = CountedSteps(entries);
            var before = 0;
            for (var i = 0; i < index; i++)
                if (IsCounted(entries[i])) before++;

            var card = new TutorialCardModel
            {
                State = done ? TutorialCardState.Done : TutorialCardState.Active,
                Eyebrow = done ? DoneEyebrow : Eyebrow,
                Title = entry.title ?? string.Empty,
                TitleAccent = entry.accent,
                Message = entry.message ?? string.Empty,
                Note = entry.note ?? string.Empty,
                Picture = entry.picture,
                PipCount = counted,
            };

            if (IsCounted(entry))
            {
                card.Counter = Counter(before + 1, counted);
                card.PipsDone = done ? before + 1 : before;
                card.PipCurrent = card.PipsDone < counted ? card.PipsDone : -1;
            }
            else
            {
                // An info step shows the step that comes next as the current pip.
                card.Counter = IntroCounter;
                card.HasTimer = true;
                card.TimerFill01 = condition.Progress;
                card.PipsDone = before;
                card.PipCurrent = before < counted ? before : -1;
            }

            AddObjectives(card, entry, condition);
            AddAmount(card, entry, condition);
            return card;
        }

        private static void AddObjectives(TutorialCardModel card, TutorialStepEntry entry, ITutorialCondition condition)
        {
            if (!(condition is AllOfCondition all)) return;
            var objectives = new TutorialObjectiveModel[all.Objectives.Count];
            for (var i = 0; i < objectives.Length; i++)
            {
                var authored = entry.objectives[i];
                objectives[i] = new TutorialObjectiveModel
                {
                    Text = authored.text ?? string.Empty,
                    Icon = authored.icon,
                    Done = all.Objectives[i].IsMet,
                };
            }

            card.Objectives = objectives;
            card.Wide = true;
        }

        private static void AddAmount(TutorialCardModel card, TutorialStepEntry entry, ITutorialCondition condition)
        {
            if (string.IsNullOrEmpty(entry.amountUnit) || !(condition is SignalCondition signal)) return;
            card.HasAmount = true;
            card.AmountLabel = entry.amountLabel ?? string.Empty;
            card.AmountText = string.Format(CultureInfo.InvariantCulture, "{0} / {1} {2}",
                signal.Accumulated.ToString("0.0", CultureInfo.InvariantCulture), Required(signal.Required), entry.amountUnit);
            card.AmountFill01 = signal.Progress;
        }

        // No trailing decimals when the requirement is a whole number ("10"), one decimal otherwise ("2.5").
        private static string Required(float required) =>
            required == (float)Math.Floor(required)
                ? required.ToString("0", CultureInfo.InvariantCulture)
                : required.ToString("0.0", CultureInfo.InvariantCulture);

        private static string Counter(int number, int total) =>
            string.Format(CultureInfo.InvariantCulture, "{0} / {1}", number, total);

        // Objectives or a signal make a counted step; anything else is an info (delay) step.
        public static bool IsCounted(TutorialStepEntry entry) =>
            entry != null && ((entry.objectives != null && entry.objectives.Count > 0) || TutorialStepMapper.HasSignal(entry.signalId));
    }
}

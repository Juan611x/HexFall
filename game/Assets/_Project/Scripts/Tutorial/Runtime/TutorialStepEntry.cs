using System;
using System.Collections.Generic;
using HexFall.UI;

namespace HexFall.Tutorial.Runtime
{
    // One authored tutorial step. With objectives it completes once every objective is met; otherwise a
    // non-empty signalId makes it complete after requiredAmount of that signal; otherwise it is a read-only
    // info step that completes after delaySeconds. A signalId may list several ids separated by '|'
    // ("climb_up|climb_over"); their amounts add up. The remaining fields only shape the HUD card.
    [Serializable]
    public sealed class TutorialStepEntry
    {
        public string id;
        public string message;
        public string signalId;
        public float requiredAmount = 1f;
        public float delaySeconds = 3f;

        // Dead time after the step completes, before the next step starts (its enter actions and card wait too).
        public float endDelaySeconds;

        // Environment actions run when the step starts ("show:group", "hide:group", "damage_player:30", "drain_shield").
        public List<string> enterActions = new List<string>();

        // Consecutive entries sharing a non-empty cardId are shown as one HUD card; empty means a card of its own.
        public string cardId;

        public string title;
        public string note;
        public TutorialAccent accent;
        public TutorialPicture picture;

        // The amount bar's caption and unit ("Distance", "m"); the bar is shown only when the unit is set
        // and the step counts a single signal.
        public string amountLabel;
        public string amountUnit;

        public List<TutorialObjectiveEntry> objectives = new List<TutorialObjectiveEntry>();
    }

    // One objective of a step: a line of text ticked by its own signal.
    [Serializable]
    public sealed class TutorialObjectiveEntry
    {
        public string text;
        public string signalId;
        public float requiredAmount = 1f;
        public TutorialObjectiveIcon icon;
    }
}

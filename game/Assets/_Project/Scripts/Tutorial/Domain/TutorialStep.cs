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

        public TutorialStep(string id, string message, ITutorialCondition condition, IEnumerable<string> enterActions = null)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Step id is required.", nameof(id));
            Id = id;
            Message = message ?? throw new ArgumentNullException(nameof(message));
            Condition = condition ?? throw new ArgumentNullException(nameof(condition));
            EnterActions = enterActions == null ? Array.Empty<string>() : new List<string>(enterActions).ToArray();
        }
    }
}

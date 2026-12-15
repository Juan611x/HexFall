using System;

namespace HexFall.Tutorial
{
    public sealed class TutorialStep
    {
        public string Id { get; }
        public string Message { get; }
        public ITutorialCondition Condition { get; }

        public TutorialStep(string id, string message, ITutorialCondition condition)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Step id is required.", nameof(id));
            Id = id;
            Message = message ?? throw new ArgumentNullException(nameof(message));
            Condition = condition ?? throw new ArgumentNullException(nameof(condition));
        }
    }
}

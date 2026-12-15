using System;

namespace HexFall.Tutorial.Runtime
{
    // One authored tutorial step. A non-empty signalId makes a step that completes after requiredAmount of
    // that signal; otherwise it is a read-only step that completes after delaySeconds.
    [Serializable]
    public sealed class TutorialStepEntry
    {
        public string id;
        public string message;
        public string signalId;
        public float requiredAmount = 1f;
        public float delaySeconds = 3f;
    }
}

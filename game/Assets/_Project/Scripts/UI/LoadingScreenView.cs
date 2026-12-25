using UnityEngine;
using UnityEngine.UIElements;

namespace HexFall.UI
{
    // The loading screen's elements.
    internal sealed class LoadingScreenView
    {
        private const string WaitingClass = "loading--waiting";
        // The full circle breathes while the player waits, in visible steps like the rest of the game's art.
        private const float PulseSeconds = 3.6f;
        private const float PulseDepth = 0.28f;
        private const int PulseSteps = 6;

        private readonly VisualElement _screen;
        private readonly RuneProgressElement _circle;
        private readonly Label _title;
        private readonly Label _status;
        private readonly Label _tip;

        public LoadingScreenView(VisualElement root)
        {
            _screen = root.Q<VisualElement>("loading-screen");
            _circle = root.Q<RuneProgressElement>("loading-progress");
            _title = root.Q<Label>("loading-title");
            _status = root.Q<Label>("loading-status");
            _tip = root.Q<Label>("loading-tip");
        }

        public void Describe(LoadingText text, string tip)
        {
            _title.text = text.Title;
            _status.text = text.Status;
            _tip.text = tip;
            _screen.RemoveFromClassList(WaitingClass);
            _circle.style.opacity = 1f;
        }

        public void WaitForOthers(float seconds)
        {
            _screen.AddToClassList(WaitingClass);
            _status.text = LoadingText.WaitingForOthers;
            var wave = 0.5f - 0.5f * Mathf.Cos(seconds / PulseSeconds * 2f * Mathf.PI);
            _circle.style.opacity = 1f - PulseDepth * Mathf.Round(wave * PulseSteps) / PulseSteps;
        }

        public void Draw(bool visible, float opacity, float progress)
        {
            _screen.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            _screen.style.opacity = opacity;
            _circle.Value = progress;
        }
    }
}

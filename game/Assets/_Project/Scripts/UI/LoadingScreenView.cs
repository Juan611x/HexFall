using UnityEngine.UIElements;

namespace HexFall.UI
{
    // The loading screen's elements.
    internal sealed class LoadingScreenView
    {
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
        }

        public void Draw(bool visible, float opacity, float progress)
        {
            _screen.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            _screen.style.opacity = opacity;
            _circle.Value = progress;
        }
    }
}

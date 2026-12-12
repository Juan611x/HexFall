using UnityEngine;
using UnityEngine.UIElements;

namespace HexFall.UI
{
    // The tutorial panel of the HUD: a message ("tutorial-message") over a progress bar
    // ("tutorial-progress" holding "tutorial-progress-fill"). Hidden until Show is called with a message.
    [UxmlElement]
    public partial class TutorialPanelElement : VisualElement
    {
        public TutorialPanelElement()
        {
            pickingMode = PickingMode.Ignore;
            style.display = DisplayStyle.None;
        }

        public bool IsShown => style.display == DisplayStyle.Flex;

        // An empty message has nothing to say, so it hides the panel.
        public void Show(string message, float progress01)
        {
            var text = TutorialPanelFormat.Message(message);
            if (text.Length == 0)
            {
                Hide();
                return;
            }
            var label = this.Q<Label>("tutorial-message");
            if (label != null) label.text = text;
            var fill = this.Q<VisualElement>("tutorial-progress-fill");
            if (fill != null) fill.style.width = Length.Percent(TutorialPanelFormat.FillPercent(progress01));
            style.display = DisplayStyle.Flex;
        }

        public void Hide() => style.display = DisplayStyle.None;
    }
}

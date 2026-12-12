using NUnit.Framework;
using UnityEditor;
using UnityEngine.UIElements;

namespace HexFall.UI.Tests
{
    // The tutorial panel of the HUD: the pure formatting, the element (hidden by default, message and
    // progress bar) and the view contract PlayerHud implements.
    public class TutorialPanelTests
    {
        private const string HudUxmlPath = "Assets/_Project/UI/Hud/Hud.uxml";

        private static VisualElement CloneHud()
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudUxmlPath);
            Assert.IsNotNull(tree, HudUxmlPath);
            var root = new VisualElement();
            tree.CloneTree(root);
            return root;
        }

        // ---- Format ----

        [TestCase(0.25f, 0.25f)]
        [TestCase(-1f, 0f)]
        [TestCase(7f, 1f)]
        [TestCase(float.NaN, 0f)]
        public void ProgressIsClampedToTheUnitRange(float input, float expected) =>
            Assert.AreEqual(expected, TutorialPanelFormat.Progress(input));

        [TestCase(0.5f, 50f)]
        [TestCase(2f, 100f)]
        [TestCase(-3f, 0f)]
        public void TheFillIsAPercentOfTheBar(float progress, float expected) =>
            Assert.AreEqual(expected, TutorialPanelFormat.FillPercent(progress), 0.001f);

        [Test]
        public void ANullMessageIsEmptyAndOthersAreTrimmed()
        {
            Assert.AreEqual("", TutorialPanelFormat.Message(null));
            Assert.AreEqual("Jump", TutorialPanelFormat.Message("  Jump \n"));
        }

        // ---- The HUD element ----

        [Test]
        public void ThePanelIsInTheHudAndHiddenByDefault()
        {
            var panel = CloneHud().Q<TutorialPanelElement>("tutorial-panel");
            Assert.IsNotNull(panel);
            Assert.IsFalse(panel.IsShown);
            Assert.AreEqual(DisplayStyle.None, panel.style.display.value);
            Assert.AreEqual(PickingMode.Ignore, panel.pickingMode);
        }

        [Test]
        public void ShowingThePanelFillsTheMessageAndTheBar()
        {
            var root = CloneHud();
            var panel = root.Q<TutorialPanelElement>("tutorial-panel");
            panel.Show("Press Space to jump", 0.5f);

            Assert.IsTrue(panel.IsShown);
            Assert.AreEqual("Press Space to jump", root.Q<Label>("tutorial-message").text);
            var fill = root.Q<VisualElement>("tutorial-progress-fill");
            Assert.AreEqual(LengthUnit.Percent, fill.style.width.value.unit);
            Assert.AreEqual(50f, fill.style.width.value.value, 0.001f);
        }

        [Test]
        public void TheBarIsClamped()
        {
            var root = CloneHud();
            var panel = root.Q<TutorialPanelElement>("tutorial-panel");
            panel.Show("x", 3f);
            Assert.AreEqual(100f, root.Q<VisualElement>("tutorial-progress-fill").style.width.value.value, 0.001f);
            panel.Show("x", -3f);
            Assert.AreEqual(0f, root.Q<VisualElement>("tutorial-progress-fill").style.width.value.value, 0.001f);
        }

        [Test]
        public void AnEmptyMessageHidesThePanel()
        {
            var panel = CloneHud().Q<TutorialPanelElement>("tutorial-panel");
            panel.Show("Jump", 0f);
            panel.Show(null, 0.5f);
            Assert.IsFalse(panel.IsShown);
        }

        [Test]
        public void HidingThePanelHidesItAgain()
        {
            var panel = CloneHud().Q<TutorialPanelElement>("tutorial-panel");
            panel.Show("Jump", 0f);
            panel.Hide();
            Assert.IsFalse(panel.IsShown);
        }

        // ---- The view contract ----

        [Test]
        public void PlayerHudIsATutorialPanelView() =>
            Assert.IsTrue(typeof(ITutorialPanelView).IsAssignableFrom(typeof(PlayerHud)));
    }
}

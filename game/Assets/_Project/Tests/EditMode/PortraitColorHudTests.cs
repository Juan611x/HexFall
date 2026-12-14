using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // The adapter on the wizard that pushes the local suit color to the HUD portrait.
    public class PortraitColorHudTests
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Characters/PlayerWizard.prefab";

        private readonly List<Object> _made = new List<Object>();

        private sealed class FakeView : IPortraitView
        {
            public Color Tint;
            public int Calls;

            public void SetPortraitColor(Color tint)
            {
                Tint = tint;
                Calls++;
            }
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private static void Invoke(Component c, string method) =>
            c.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(c, null);

        private (WizardSuit suit, PortraitColorHud adapter) NewWizard(WizardColor color)
        {
            var wizard = new GameObject("Wizard");
            _made.Add(wizard);
            var suit = wizard.AddComponent<WizardSuit>();
            suit.Color = color;
            return (suit, wizard.AddComponent<PortraitColorHud>());
        }

        [Test]
        public void A_bound_adapter_pushes_the_suit_color_at_once()
        {
            var (_, adapter) = NewWizard(WizardColor.Red);
            var view = new FakeView();
            adapter.Bind(view);
            Assert.AreEqual(WizardPalette.SuitColor(WizardColor.Red), view.Tint);
            Assert.AreEqual(1, view.Calls);
        }

        [Test]
        public void Changing_the_suit_color_pushes_the_new_color_once()
        {
            var (suit, adapter) = NewWizard(WizardColor.Red);
            var view = new FakeView();
            adapter.Bind(view);

            suit.Color = WizardColor.Orange;
            adapter.Refresh();
            adapter.Refresh();

            Assert.AreEqual(WizardPalette.SuitColor(WizardColor.Orange), view.Tint);
            Assert.AreEqual(2, view.Calls);
        }

        [Test]
        public void An_unchanged_color_is_not_pushed_again()
        {
            var (_, adapter) = NewWizard(WizardColor.Purple);
            var view = new FakeView();
            adapter.Bind(view);
            for (var i = 0; i < 5; i++) adapter.Refresh();
            Assert.AreEqual(1, view.Calls);
        }

        [Test]
        public void Rebinding_pushes_the_current_color_to_the_new_view()
        {
            var (_, adapter) = NewWizard(WizardColor.Gray);
            adapter.Bind(new FakeView());
            var second = new FakeView();
            adapter.Bind(second);
            Assert.AreEqual(1, second.Calls);
        }

        [Test]
        public void An_unbound_adapter_does_nothing()
        {
            var (_, adapter) = NewWizard(WizardColor.Blue);
            Assert.DoesNotThrow(() => adapter.Refresh());
        }

        // A HUD created after the wizard still gets the color: the adapter keeps looking while unbound.
        [Test]
        public void A_hud_that_appears_late_is_bound_by_a_retry_while_unbound()
        {
            var (_, adapter) = NewWizard(WizardColor.Yellow);
            var view = new FakeView();
            IPortraitView found = null;
            adapter.ViewFinder = () => found;

            Invoke(adapter, "Update");
            Assert.AreEqual(0, view.Calls);

            found = view;
            for (var i = 0; i < 60 && view.Calls == 0; i++) Invoke(adapter, "Update");
            Assert.Greater(view.Calls, 0);
        }

        // A HUD that is destroyed (scene reload) is no longer bound: a new one gets the color.
        [Test]
        public void A_destroyed_hud_is_rebound_to_a_new_one()
        {
            var (_, adapter) = NewWizard(WizardColor.Orange);
            var old = new GameObject("OldHud");
            _made.Add(old);
            adapter.Bind(old.AddComponent<UnityView>());
            Object.DestroyImmediate(old);

            var replacement = new FakeView();
            adapter.ViewFinder = () => replacement;
            for (var i = 0; i < 60 && replacement.Calls == 0; i++) Invoke(adapter, "Update");

            Assert.AreEqual(1, replacement.Calls);
            Assert.AreEqual(WizardPalette.SuitColor(WizardColor.Orange), replacement.Tint);
        }

        [Test]
        public void Refreshing_after_the_hud_is_destroyed_does_not_throw()
        {
            var (_, adapter) = NewWizard(WizardColor.Orange);
            var old = new GameObject("OldHud");
            _made.Add(old);
            var view = old.AddComponent<UnityView>();
            adapter.Bind(view);
            Object.DestroyImmediate(old);
            Assert.DoesNotThrow(() => adapter.Refresh());
        }

        public sealed class UnityView : MonoBehaviour, IPortraitView
        {
            public void SetPortraitColor(Color tint) { }
        }

        [Test]
        public void Once_bound_the_adapter_stops_looking()
        {
            var (_, adapter) = NewWizard(WizardColor.Blue);
            adapter.Bind(new FakeView());
            var lookups = 0;
            adapter.ViewFinder = () => { lookups++; return null; };
            for (var i = 0; i < 40; i++) Invoke(adapter, "Update");
            Assert.AreEqual(0, lookups);
        }

        [Test]
        public void The_player_prefab_has_the_portrait_color_adapter()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            Assert.IsNotNull(prefab, PlayerPrefabPath);
            Assert.IsNotNull(prefab.GetComponent<PortraitColorHud>());
            Assert.IsNotNull(prefab.GetComponent<WizardSuit>(), "the adapter reads the suit on the same root");
        }
    }
}

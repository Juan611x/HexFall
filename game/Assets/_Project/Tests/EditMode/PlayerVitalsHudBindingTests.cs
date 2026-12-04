using System.Reflection;
using HexFall.Player;
using HexFall.UI;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // Only the wizard in front of this screen may drive the HUD, and it finds the HUD even when the HUD appears
    // after it (a networked wizard spawns after the scene loaded).
    public class PlayerVitalsHudBindingTests
    {
        private sealed class FakeView : IPlayerStatusView
        {
            public int Shows;
            public PlayerStatus Last;

            public void Show(PlayerStatus status)
            {
                Shows++;
                Last = status;
            }
        }

        private GameObject _go;
        private PlayerVitals _vitals;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("Wizard");
            Invoke(_go.AddComponent<PlayerCombat>(), "Awake");
            _vitals = _go.AddComponent<PlayerVitals>();
            Invoke(_vitals, "Awake");
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        private static void Invoke(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, null);

        private static void SetFinder(PlayerVitals vitals, System.Func<IPlayerStatusView> finder) =>
            typeof(PlayerVitals).GetField("ViewFinder", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(vitals, finder);

        [Test]
        public void A_hud_that_appears_after_the_wizard_gets_the_replicated_state_not_the_local_one()
        {
            FakeView hud = null;
            SetFinder(_vitals, () => hud);
            Invoke(_vitals, "Start");
            _vitals.UseReplicatedState(true);
            _vitals.ApplyReplicated(40, 100, 1, 3);

            hud = new FakeView();
            for (var i = 0; i < 20; i++) Invoke(_vitals, "Update");

            Assert.AreEqual(40, hud.Last.Health, "the late HUD shows what the server said, not full local health");
            Assert.AreEqual(1, hud.Last.ShieldCharges);
        }

        [Test]
        public void In_view_mode_start_does_not_overwrite_the_replicated_state_with_local_health()
        {
            var hud = new FakeView();
            SetFinder(_vitals, () => hud);
            _vitals.UseReplicatedState(true);
            _vitals.ApplyReplicated(40, 100, 1, 3);

            Invoke(_vitals, "Start");

            Assert.AreEqual(40, hud.Last.Health);
        }

        [Test]
        public void A_disabled_copy_never_writes_to_the_hud()
        {
            var hud = new FakeView();
            SetFinder(_vitals, () => hud);
            Invoke(_vitals, "Start");
            var before = hud.Shows;
            _vitals.UseReplicatedState(true);
            _vitals.enabled = false;

            _vitals.ApplyReplicated(10, 100, 0, 3);

            Assert.AreEqual(before, hud.Shows, "a remote copy keeps its vitals disabled and must not drive the HUD");
        }

        [Test]
        public void A_disabled_copy_does_not_bind_a_hud()
        {
            var hud = new FakeView();
            var searched = false;
            SetFinder(_vitals, () => { searched = true; return hud; });
            _vitals.enabled = false;

            Invoke(_vitals, "Start");

            Assert.IsFalse(searched && hud.Shows > 0, "a disabled copy never binds or pushes to the HUD");
            Assert.AreEqual(0, hud.Shows);
        }
    }
}

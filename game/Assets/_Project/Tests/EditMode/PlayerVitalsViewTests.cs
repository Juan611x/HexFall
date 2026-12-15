using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using HexFall.UI;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // In a networked match the server owns health and shield: PlayerVitals becomes a view of the state it is
    // handed and never applies damage itself. Offline it is the health it always was.
    public class PlayerVitalsViewTests
    {
        private GameObject _go;
        private PlayerVitals _vitals;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("Wizard");
            var combat = _go.AddComponent<PlayerCombat>();
            Invoke(combat, "Awake");
            _vitals = _go.AddComponent<PlayerVitals>();
            Invoke(_vitals, "Awake");
            Invoke(_vitals, "Start");
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        private static void Invoke(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, null);

        private static HitInfo Hit(int damage) => new HitInfo(damage, null, Vector3.zero, Vector3.up);

        [Test]
        public void Offline_a_hit_is_taken_locally_as_before()
        {
            Assert.IsFalse(_vitals.UsesReplicatedState);

            _vitals.TakeHit(Hit(30));

            Assert.AreEqual(70, _vitals.Status.Health);
        }

        [Test]
        public void In_view_mode_a_client_side_hit_changes_nothing()
        {
            _vitals.UseReplicatedState(true);

            _vitals.TakeHit(Hit(30));

            Assert.AreEqual(100, _vitals.Status.Health, "the server is the only one that applies damage");
        }

        [Test]
        public void Offline_a_hit_that_got_through_shows_the_hit_feedback_at_the_hit_point()
        {
            _go.AddComponent<HitFeedback>();
            var popups = new List<(Vector3 At, int Amount)>();
            void Collect(Vector3 at, int amount) => popups.Add((at, amount));
            DamageFeed.Dealt += Collect;
            try
            {
                _vitals.TakeHit(new HitInfo(30, null, new Vector3(1f, 2f, 3f), Vector3.up));
            }
            finally
            {
                DamageFeed.Dealt -= Collect;
            }

            Assert.AreEqual(1, popups.Count);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), popups[0].At);
            Assert.AreEqual(30, popups[0].Amount);
        }

        [Test]
        public void In_view_mode_a_client_side_hit_shows_no_feedback()
        {
            _go.AddComponent<HitFeedback>();
            _vitals.UseReplicatedState(true);
            var popups = 0;
            void Collect(Vector3 at, int amount) => popups++;
            DamageFeed.Dealt += Collect;
            try
            {
                _vitals.TakeHit(Hit(30));
            }
            finally
            {
                DamageFeed.Dealt -= Collect;
            }

            Assert.AreEqual(0, popups, "the server's hit message drives the feedback of a networked wizard");
        }

        [Test]
        public void In_view_mode_healing_locally_is_refused()
        {
            _vitals.UseReplicatedState(true);
            _vitals.ApplyReplicated(40, 100, 3, 3);

            Assert.IsFalse(_vitals.Heal(25));

            Assert.AreEqual(40, _vitals.Status.Health);
        }

        [Test]
        public void The_replicated_state_is_what_the_hud_status_shows()
        {
            _vitals.UseReplicatedState(true);

            _vitals.ApplyReplicated(64, 120, 1, 4);

            Assert.AreEqual(64, _vitals.Status.Health);
            Assert.AreEqual(120, _vitals.Status.MaxHealth);
            Assert.AreEqual(1, _vitals.Status.ShieldCharges);
            Assert.AreEqual(4, _vitals.Status.MaxShieldCharges);
        }

        [Test]
        public void A_replicated_state_is_ignored_offline_and_after_leaving_view_mode()
        {
            _vitals.ApplyReplicated(10, 100, 0, 3);
            Assert.AreEqual(100, _vitals.Status.Health, "offline there is nothing to view");

            _vitals.UseReplicatedState(true);
            _vitals.ApplyReplicated(10, 100, 0, 3);
            _vitals.UseReplicatedState(false);
            _vitals.TakeHit(Hit(30));

            Assert.AreEqual(70, _vitals.Status.Health, "back to local health from full, not from the viewed state");
        }
    }
}

using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The local player's damage signal: raised once per hit on the owning copy, with what the hit did.
    public class LocalDamageFeedTests
    {
        private readonly List<LocalDamage> _received = new List<LocalDamage>();
        private GameObject _go;
        private PlayerVitals _vitals;

        private void OnReceived(LocalDamage damage) => _received.Add(damage);

        [SetUp]
        public void SetUp()
        {
            _received.Clear();
            LocalDamageFeed.Received += OnReceived;
            _go = new GameObject("Wizard");
            Invoke(_go.AddComponent<PlayerCombat>(), "Awake");
            _vitals = _go.AddComponent<PlayerVitals>();
            Invoke(_vitals, "Awake");
            Invoke(_vitals, "Start");
        }

        [TearDown]
        public void TearDown()
        {
            LocalDamageFeed.Received -= OnReceived;
            Object.DestroyImmediate(_go);
        }

        private static void Invoke(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, null);

        [Test]
        public void Report_hands_the_damage_to_every_listener()
        {
            var damage = new LocalDamage(12, ParryGrade.Partial, new Vector3(1f, 2f, 3f), 100);

            LocalDamageFeed.Report(damage);

            Assert.AreEqual(1, _received.Count);
            Assert.AreEqual(12, _received[0].Taken);
            Assert.AreEqual(ParryGrade.Partial, _received[0].Grade);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), _received[0].Origin);
            Assert.AreEqual(100, _received[0].MaxHealth);
        }

        [Test]
        public void An_offline_hit_is_reported_once_with_what_was_taken_and_where_it_came_from()
        {
            var attacker = new GameObject("Attacker");
            attacker.transform.position = new Vector3(5f, 0f, 5f);
            try
            {
                _vitals.TakeHit(new HitInfo(30, attacker, new Vector3(0f, 1f, 0f), Vector3.up));
            }
            finally
            {
                Object.DestroyImmediate(attacker);
            }

            Assert.AreEqual(1, _received.Count);
            Assert.AreEqual(30, _received[0].Taken);
            Assert.AreEqual(ParryGrade.None, _received[0].Grade);
            Assert.AreEqual(new Vector3(5f, 0f, 5f), _received[0].Origin, "the attacker's position");
            Assert.AreEqual(100, _received[0].MaxHealth);
        }

        [Test]
        public void Without_an_attacker_the_origin_is_the_hit_point()
        {
            _vitals.TakeHit(new HitInfo(10, null, new Vector3(0f, 1f, 4f), Vector3.up));

            Assert.AreEqual(1, _received.Count);
            Assert.AreEqual(new Vector3(0f, 1f, 4f), _received[0].Origin);
        }

        [Test]
        public void A_hit_that_deals_nothing_is_still_reported_with_zero_taken()
        {
            _vitals.TakeHit(new HitInfo(0, null, Vector3.zero, Vector3.up));

            Assert.AreEqual(1, _received.Count);
            Assert.AreEqual(0, _received[0].Taken);
        }

        [Test]
        public void In_view_mode_a_client_side_hit_reports_nothing()
        {
            _vitals.UseReplicatedState(true);

            _vitals.TakeHit(new HitInfo(30, null, Vector3.zero, Vector3.up));

            Assert.AreEqual(0, _received.Count, "the server's confirmed hit is what reports in a match");
        }
    }
}

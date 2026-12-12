using System.Collections.Generic;
using HexFall.Player;
using HexFall.Player.Server;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // A pickup announces on PickupFeed only when it was collected offline and actually gave something.
    public class PickupFeedTests
    {
        private sealed class TestPickup : Pickup
        {
            public bool Gives = true;
            public override PickupKind Kind => PickupKind.ShieldRefill;
            public void Wake() => Awake();
            protected override bool TryApply(GameObject collector) => Gives;
        }

        private sealed class FakeAuthority : IPickupAuthority
        {
            public bool Governs { get; set; } = true;
            public void Touched(Pickup pickup, GameObject collector) { }
        }

        private readonly List<(PickupKind Kind, GameObject Collector)> _seen = new List<(PickupKind, GameObject)>();
        private readonly List<Object> _made = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            _seen.Clear();
            PickupFeed.Collected += OnCollected;
        }

        [TearDown]
        public void TearDown()
        {
            PickupFeed.Collected -= OnCollected;
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private void OnCollected(PickupKind kind, GameObject collector) => _seen.Add((kind, collector));

        private TestPickup NewPickup()
        {
            var go = new GameObject("pickup");
            _made.Add(go);
            go.AddComponent<BoxCollider>();
            var pickup = go.AddComponent<TestPickup>();
            pickup.Wake();
            return pickup;
        }

        private GameObject NewCollector()
        {
            var go = new GameObject("collector");
            _made.Add(go);
            return go;
        }

        [Test]
        public void AnOfflineCollectThatGivesSomethingIsReportedOnce()
        {
            var pickup = NewPickup();
            var collector = NewCollector();

            Assert.IsTrue(pickup.TryCollect(collector));

            Assert.AreEqual(1, _seen.Count);
            Assert.AreEqual(PickupKind.ShieldRefill, _seen[0].Kind);
            Assert.AreSame(collector, _seen[0].Collector);
        }

        [Test]
        public void ACollectThatGivesNothingIsNotReported()
        {
            var pickup = NewPickup();
            pickup.Gives = false;

            Assert.IsFalse(pickup.TryCollect(NewCollector()));

            Assert.AreEqual(0, _seen.Count);
        }

        [Test]
        public void AGovernedPickupIsNotReported()
        {
            var pickup = NewPickup();
            pickup.Authority = new FakeAuthority();

            pickup.TryCollect(NewCollector());

            Assert.AreEqual(0, _seen.Count);
        }

        [Test]
        public void AnAuthorityThatDoesNotGovernLeavesTheOfflineReport()
        {
            var pickup = NewPickup();
            pickup.Authority = new FakeAuthority { Governs = false };

            pickup.TryCollect(NewCollector());

            Assert.AreEqual(1, _seen.Count);
        }

        [Test]
        public void AThrowingListenerDoesNotUndoTheCollect()
        {
            var pickup = NewPickup();
            void Throwing(PickupKind k, GameObject c) => throw new System.InvalidOperationException("listener");
            PickupFeed.Collected += Throwing;
            try
            {
                try { pickup.TryCollect(NewCollector()); } catch (System.InvalidOperationException) { }
                Assert.IsFalse(pickup.IsShown, "the pickup was already taken when the listener ran");
            }
            finally
            {
                PickupFeed.Collected -= Throwing;
            }
        }
    }
}

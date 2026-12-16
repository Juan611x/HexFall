using System.Collections.Generic;
using HexFall.Tutorial;
using HexFall.Tutorial.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // A zone raises "zone:<id>" once when the local player enters it, and ignores everything else.
    public class TutorialZoneTests
    {
        private sealed class Sink : ITutorialSignalSink
        {
            public readonly List<TutorialSignal> Signals = new List<TutorialSignal>();
            public void Raise(TutorialSignal signal) => Signals.Add(signal);
        }

        private GameObject _zoneObject;
        private GameObject _player;
        private GameObject _stranger;
        private TutorialZone _zone;
        private Sink _sink;
        private BoxCollider _playerBody;
        private BoxCollider _playerFeet;
        private BoxCollider _strangerBody;

        [SetUp]
        public void SetUp()
        {
            _zoneObject = new GameObject("Zone");
            _zoneObject.AddComponent<BoxCollider>();
            _zone = _zoneObject.AddComponent<TutorialZone>();
            typeof(TutorialZone).GetField("zoneId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(_zone, "courtyard");
            _player = new GameObject("Player");
            _playerBody = _player.AddComponent<BoxCollider>();
            var feet = new GameObject("Feet");
            feet.transform.SetParent(_player.transform);
            _playerFeet = feet.AddComponent<BoxCollider>();
            _stranger = new GameObject("Dummy");
            _strangerBody = _stranger.AddComponent<BoxCollider>();
            _sink = new Sink();
            _zone.Bind(_sink, _player);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_zoneObject);
            Object.DestroyImmediate(_player);
            Object.DestroyImmediate(_stranger);
        }

        [Test]
        public void TheZoneExposesItsId() => Assert.AreEqual("courtyard", _zone.ZoneId);

        [Test]
        public void ThePlayerEnteringRaisesTheZoneSignal()
        {
            _zone.NotifyEntered(_playerBody);
            Assert.AreEqual(1, _sink.Signals.Count);
            Assert.AreEqual("zone:courtyard", _sink.Signals[0].Id);
        }

        [Test]
        public void AColliderUnderThePlayerCountsAsThePlayer()
        {
            _zone.NotifyEntered(_playerFeet);
            Assert.AreEqual(1, _sink.Signals.Count);
        }

        [Test]
        public void SomeoneElseEnteringRaisesNothing()
        {
            _zone.NotifyEntered(_strangerBody);
            Assert.IsEmpty(_sink.Signals);
        }

        [Test]
        public void SeveralPlayerCollidersEnteringRaiseOnlyOnce()
        {
            _zone.NotifyEntered(_playerBody);
            _zone.NotifyEntered(_playerFeet);
            Assert.AreEqual(1, _sink.Signals.Count);
        }

        [Test]
        public void LeavingAndEnteringAgainRaisesAgain()
        {
            _zone.NotifyEntered(_playerBody);
            _zone.NotifyExited(_playerBody);
            _zone.NotifyEntered(_playerBody);
            Assert.AreEqual(2, _sink.Signals.Count);
        }

        [Test]
        public void StayingInsideWithOneColliderLeftDoesNotRaiseAgain()
        {
            _zone.NotifyEntered(_playerBody);
            _zone.NotifyEntered(_playerFeet);
            _zone.NotifyExited(_playerFeet);
            _zone.NotifyEntered(_playerFeet);
            Assert.AreEqual(1, _sink.Signals.Count);
        }

        [Test]
        public void StayingInsideRaisesTheSignalAgainForAStepThatStartedLater()
        {
            _zone.NotifyEntered(_playerBody);
            _zone.NotifyStayed(_playerBody);
            Assert.AreEqual(2, _sink.Signals.Count);
            Assert.AreEqual("zone:courtyard", _sink.Signals[1].Id);
        }

        [Test]
        public void SomeoneElseStayingInsideRaisesNothing()
        {
            _zone.NotifyStayed(_strangerBody);
            Assert.AreEqual(0, _sink.Signals.Count);
        }

        [Test]
        public void ADestroyedColliderInsideDoesNotBlockTheNextEntry()
        {
            _zone.NotifyEntered(_playerBody);
            Object.DestroyImmediate(_playerBody);
            _zone.NotifyEntered(_playerFeet);
            Assert.AreEqual(2, _sink.Signals.Count);
        }

        [Test]
        public void ADisabledColliderInsideDoesNotBlockTheNextEntry()
        {
            _zone.NotifyEntered(_playerBody);
            _playerBody.enabled = false;
            _zone.NotifyEntered(_playerFeet);
            Assert.AreEqual(2, _sink.Signals.Count);
        }

        [Test]
        public void DisablingTheZoneResetsThePresence()
        {
            _zone.NotifyEntered(_playerBody);
            typeof(TutorialZone).GetMethod("OnDisable", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(_zone, null);
            _zone.NotifyEntered(_playerBody);
            Assert.AreEqual(2, _sink.Signals.Count);
        }

        [Test]
        public void AnUnboundZoneRaisesNothing()
        {
            _zone.Unbind();
            _zone.NotifyEntered(_playerBody);
            Assert.IsEmpty(_sink.Signals);
        }

        [Test]
        public void NullArgumentsAreHandled()
        {
            Assert.DoesNotThrow(() => _zone.NotifyEntered(null));
            Assert.DoesNotThrow(() => _zone.NotifyExited(null));
            Assert.Throws<System.ArgumentNullException>(() => _zone.Bind(null, _player));
            Assert.Throws<System.ArgumentNullException>(() => _zone.Bind(_sink, null));
        }

        [Test]
        public void TheZoneColliderIsMadeATriggerOnAwake()
        {
            var go = new GameObject("Z2");
            try
            {
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = false;
                var zone = go.AddComponent<TutorialZone>();
                typeof(TutorialZone).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(zone, null);
                Assert.IsTrue(box.isTrigger);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}

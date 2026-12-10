using HexFall.World.RuneCircles;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The respawn circle component on a throwaway object: it follows its timeline, scales the root and cleans itself up.
    public class RespawnCircleVfxTests
    {
        private GameObject _go;
        private GameObject _parent;

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
            if (_parent != null) Object.DestroyImmediate(_parent);
        }

        private RespawnCircleVfx New(float autoClose = 0f)
        {
            _go = new GameObject("RespawnCircle");
            var vfx = _go.AddComponent<RespawnCircleVfx>();
            vfx.Configure(1.2f, 0.5f, 0.4f, autoClose);
            return vfx;
        }

        [Test]
        public void DefaultsFitAWizardAndMatchTheSpec()
        {
            _go = new GameObject("RespawnCircle");
            var vfx = _go.AddComponent<RespawnCircleVfx>();
            Assert.AreEqual(1.2f, vfx.Radius, 1e-4f);
            Assert.AreEqual(0.5f, vfx.GrowSeconds, 1e-4f);
            Assert.AreEqual(0.4f, vfx.ShrinkSeconds, 1e-4f);
            Assert.AreEqual(0f, vfx.AutoCloseAfter);
        }

        [Test]
        public void GrowsTheRootFromZeroToTheRadius()
        {
            var vfx = New();
            vfx.Open();
            vfx.Tick(0f);
            Assert.AreEqual(Vector3.zero, _go.transform.localScale);
            vfx.Tick(0.5f);
            Assert.AreEqual(new Vector3(1.2f, 1.2f, 1.2f), _go.transform.localScale);
        }

        [Test]
        public void RaisesOpenedOnceWhenTheCircleIsFull()
        {
            var vfx = New();
            var opened = 0;
            vfx.Opened += () => opened++;
            vfx.Open();
            vfx.Tick(0.25f);
            Assert.AreEqual(0, opened);
            vfx.Tick(0.25f);
            vfx.Tick(5f);
            Assert.AreEqual(1, opened);
        }

        [Test]
        public void CloseShrinksThenDestroysTheObject()
        {
            var vfx = New();
            vfx.Open();
            vfx.Tick(0.5f);
            vfx.Close();
            vfx.Tick(0.2f);
            Assert.IsTrue(_go != null);
            Assert.Less(_go.transform.localScale.x, 1.2f);
            Assert.Greater(_go.transform.localScale.x, 0f);
            vfx.Tick(0.3f);
            Assert.IsTrue(_go == null, "The finished circle removes itself.");
        }

        [Test]
        public void AutoCloseStartsShrinkingAfterTheHold()
        {
            var vfx = New(autoClose: 1f);
            vfx.Open();
            vfx.Tick(0.5f);
            Assert.AreEqual(RespawnCirclePhase.Open, vfx.Phase);
            vfx.Tick(0.9f);
            Assert.AreEqual(RespawnCirclePhase.Open, vfx.Phase);
            vfx.Tick(0.2f);
            Assert.AreEqual(RespawnCirclePhase.Shrinking, vfx.Phase);
        }

        [Test]
        public void ManualModeStaysOpenUntilClosed()
        {
            var vfx = New(autoClose: 0f);
            vfx.Open();
            vfx.Tick(0.5f);
            vfx.Tick(60f);
            Assert.AreEqual(RespawnCirclePhase.Open, vfx.Phase);
        }

        [Test]
        public void StaysWhereItWasPlacedAndUnparentedThroughoutItsLife()
        {
            var vfx = New();
            _go.transform.position = new Vector3(3f, 0f, 4f);
            vfx.Open();
            AssertPlacedAndFree(vfx.Tick, 0.25f);
            AssertPlacedAndFree(vfx.Tick, 0.25f);
            AssertPlacedAndFree(vfx.Tick, 1f);
            vfx.Close();
            AssertPlacedAndFree(vfx.Tick, 0.2f);
            Assert.IsNotNull(_go, "Still shrinking, so still alive.");
        }

        private void AssertPlacedAndFree(System.Action<float> tick, float dt)
        {
            tick(dt);
            Assert.IsNull(_go.transform.parent, "The circle never attaches itself to anything.");
            Assert.AreEqual(new Vector3(3f, 0f, 4f), _go.transform.position);
        }

        [Test]
        public void KeepsItsParentUntouchedWhenPlacedUnderOne()
        {
            _parent = new GameObject("Holder");
            _parent.transform.position = new Vector3(10f, 0f, 0f);
            var vfx = New();
            _go.transform.SetParent(_parent.transform, false);
            vfx.Open();
            vfx.Tick(0.5f);
            vfx.Close();
            vfx.Tick(0.1f);
            Assert.AreSame(_parent.transform, _go.transform.parent, "It neither detaches nor moves to another parent.");
        }

        [Test]
        public void AutoCloseCarriesTheOvershootOfTheOpeningTick()
        {
            _go = new GameObject("RespawnCircle");
            var vfx = _go.AddComponent<RespawnCircleVfx>();
            vfx.Configure(1.2f, 0.5f, 0.4f, 2f);
            vfx.Open();
            vfx.Tick(0.6f);
            vfx.Tick(1.8f);
            Assert.AreEqual(RespawnCirclePhase.Open, vfx.Phase);
            vfx.Tick(0.1f);
            Assert.AreEqual(RespawnCirclePhase.Shrinking, vfx.Phase);
        }

        [Test]
        public void AutoCloseIgnoresNegativeSteps()
        {
            var vfx = New(autoClose: 1f);
            vfx.Open();
            vfx.Tick(0.5f);
            vfx.Tick(-3f);
            vfx.Tick(0.9f);
            Assert.AreEqual(RespawnCirclePhase.Open, vfx.Phase);
            vfx.Tick(0.1f);
            Assert.AreEqual(RespawnCirclePhase.Shrinking, vfx.Phase);
        }

        private ParticleSystem AddParticles(float lifetime, float simulationSpeed)
        {
            var child = new GameObject("Particles");
            child.transform.SetParent(_go.transform, false);
            var particles = child.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.startLifetime = lifetime;
            main.simulationSpeed = simulationSpeed;
            return particles;
        }

        [Test]
        public void OpenPlaysTheParticlesAndCloseStopsEmittingButLetsThemLive()
        {
            var vfx = New();
            var particles = AddParticles(2f, 1f);
            Assert.IsFalse(particles.isEmitting);
            vfx.Open();
            Assert.IsTrue(particles.isEmitting, "Open starts the rising particles.");
            vfx.Tick(0.5f);
            vfx.Close();
            Assert.IsFalse(particles.isEmitting, "Close stops new particles.");
            Assert.IsTrue(_go != null, "The circle waits for the particles to drain.");
        }

        [Test]
        public void IsRemovedOnlyAfterTheParticlesDrain()
        {
            var vfx = New();
            AddParticles(2f, 2f);
            vfx.Open();
            vfx.Tick(0.5f);
            vfx.Close();
            vfx.Tick(0.4f);
            Assert.AreEqual(RespawnCirclePhase.Done, vfx.Phase);
            Assert.AreEqual(1f, vfx.DrainDelay, 1e-4f, "Lifetime 2 s at simulation speed 2 drains in 1 s.");
            Assert.IsTrue(_go != null, "Shrunk, but the last particles are still alive.");
            vfx.Tick(0.9f);
            Assert.IsTrue(_go != null);
            vfx.Tick(0.2f);
            Assert.IsTrue(_go == null, "Removed once the drain delay has passed.");
        }

        [Test]
        public void ClosingBeforeOpeningStillDrainsThenRemoves()
        {
            var vfx = New();
            AddParticles(0.5f, 1f);
            vfx.Close();
            Assert.AreEqual(RespawnCirclePhase.Done, vfx.Phase);
            Assert.IsTrue(_go != null, "Particles still need to drain.");
            vfx.Tick(0.6f);
            Assert.IsTrue(_go == null);
        }

        [Test]
        public void SpawnsHiddenUntilOpened()
        {
            var vfx = New();
            vfx.Tick(1f);
            Assert.AreEqual(Vector3.zero, _go.transform.localScale);
            Assert.AreEqual(RespawnCirclePhase.Idle, vfx.Phase);
        }

        [Test]
        public void AutoCloseStopsEmittingDuringTheShrinkWithoutCallingClose()
        {
            var vfx = New(autoClose: 1f);
            var particles = AddParticles(2f, 1f);
            vfx.Open();
            Assert.IsTrue(particles.isEmitting);
            vfx.Tick(0.5f);
            vfx.Tick(0.9f);
            Assert.IsTrue(particles.isEmitting, "Still holding open.");
            vfx.Tick(0.2f);
            Assert.AreEqual(RespawnCirclePhase.Shrinking, vfx.Phase);
            Assert.IsFalse(particles.isEmitting, "Auto-close stops new particles like Close does.");
            Assert.IsTrue(_go != null);
        }

        [Test]
        public void SetAutoCloseAfterMidLifeAppliesToTheRunningHold()
        {
            var vfx = New(autoClose: 0f);
            vfx.Open();
            vfx.Tick(0.5f);
            vfx.Tick(1f);
            Assert.AreEqual(RespawnCirclePhase.Open, vfx.Phase);
            vfx.SetAutoCloseAfter(2f);
            Assert.AreEqual(2f, vfx.AutoCloseAfter, 1e-4f);
            vfx.Tick(0.9f);
            Assert.AreEqual(RespawnCirclePhase.Open, vfx.Phase, "1.9 s open, hold is 2 s.");
            vfx.Tick(0.2f);
            Assert.AreEqual(RespawnCirclePhase.Shrinking, vfx.Phase);
        }

        [Test]
        public void SetAutoCloseAfterWhileGrowingIsCountedFromFullyOpen()
        {
            var vfx = New(autoClose: 0f);
            vfx.Open();
            vfx.Tick(0.25f);
            vfx.SetAutoCloseAfter(1f);
            vfx.Tick(0.25f + 0.9f);
            Assert.AreEqual(RespawnCirclePhase.Open, vfx.Phase);
            vfx.Tick(0.1f);
            Assert.AreEqual(RespawnCirclePhase.Shrinking, vfx.Phase);
        }
    }
}

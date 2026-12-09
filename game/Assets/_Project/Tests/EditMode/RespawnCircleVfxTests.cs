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
        public void NeverReparentsItself()
        {
            _parent = new GameObject("Player");
            var vfx = New();
            vfx.Open();
            vfx.Tick(0.5f);
            vfx.Close();
            Assert.IsNull(_go.transform.parent);
            _parent.transform.position = Vector3.one;
            Assert.AreEqual(Vector3.zero, _go.transform.position);
        }

        [Test]
        public void SpawnsHiddenUntilOpened()
        {
            var vfx = New();
            vfx.Tick(1f);
            Assert.AreEqual(Vector3.zero, _go.transform.localScale);
            Assert.AreEqual(RespawnCirclePhase.Idle, vfx.Phase);
        }
    }
}

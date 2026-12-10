using System.Collections;
using HexFall.World.RuneCircles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HexFall.Net.Tests
{
    // The respawn circle removes itself through the engine in play mode, so switching it off after it closed
    // can never leave it behind.
    public class RespawnCircleRemovalTests
    {
        private GameObject _go;

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.Destroy(_go);
        }

        private RespawnCircleVfx NewWithParticles()
        {
            _go = new GameObject("RespawnCircle");
            var child = new GameObject("Particles");
            child.transform.SetParent(_go.transform, false);
            var particles = child.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.startLifetime = 0.3f;
            return _go.AddComponent<RespawnCircleVfx>();
        }

        [UnityTest]
        public IEnumerator IsRemovedEvenWhenTheWholeObjectIsDeactivatedAfterClosing()
        {
            var vfx = NewWithParticles();
            vfx.Open();
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(RespawnCirclePhase.Open, vfx.Phase);
            vfx.Close();
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(RespawnCirclePhase.Done, vfx.Phase);
            _go.SetActive(false);
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(_go == null, "The engine timer removes the circle without any Tick.");
        }

        [UnityTest]
        public IEnumerator IsRemovedWhenTheComponentIsDisabledRightAfterTheShrinkEnds()
        {
            var vfx = NewWithParticles();
            vfx.Open();
            yield return new WaitForSeconds(0.7f);
            vfx.Close();
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(RespawnCirclePhase.Done, vfx.Phase);
            vfx.enabled = false;
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(_go == null);
        }
    }
}

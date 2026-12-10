using System;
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
        // Upper bound for any wait; the circle needs about 2 s in total, so a pass never waits this long.
        private const float Timeout = 10f;

        // The particles live 0.3 s, so the drain after the shrink is 0.3 s; the margin only absorbs frame jitter.
        private const float ParticleLifetime = 0.3f;
        private const float Margin = 1f;

        private GameObject _go;

        [TearDown]
        public void TearDown()
        {
            if (_go != null) UnityEngine.Object.Destroy(_go);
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
            main.startLifetime = ParticleLifetime;
            return _go.AddComponent<RespawnCircleVfx>();
        }

        // Waits until the condition holds, failing after a generous timeout instead of guessing a fixed delay.
        private static IEnumerator WaitUntil(Func<bool> condition, string what)
        {
            var deadline = Time.realtimeSinceStartup + Timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"Timed out waiting for {what}.");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator IsRemovedEvenWhenTheWholeObjectIsDeactivatedAfterClosing()
        {
            var vfx = NewWithParticles();
            vfx.Open();
            yield return WaitUntil(() => vfx.Phase == RespawnCirclePhase.Open, "the circle to open");
            var closedAt = Time.realtimeSinceStartup;
            var shrink = vfx.ShrinkSeconds;
            vfx.Close();
            yield return WaitUntil(() => vfx.Phase == RespawnCirclePhase.Done, "the shrink to end");
            _go.SetActive(false);
            var deactivatedAt = Time.realtimeSinceStartup;
            yield return WaitUntil(() => _go == null, "the engine timer to remove the circle without any Tick");
            var now = Time.realtimeSinceStartup;
            Assert.LessOrEqual(now - deactivatedAt, ParticleLifetime + Margin, "removed promptly after the drain");
            Assert.LessOrEqual(now - closedAt, shrink + ParticleLifetime + Margin, "removed promptly after the close");
        }

        [UnityTest]
        public IEnumerator IsRemovedWhenTheComponentIsDisabledRightAfterTheShrinkEnds()
        {
            var vfx = NewWithParticles();
            vfx.Open();
            yield return WaitUntil(() => vfx.Phase == RespawnCirclePhase.Open, "the circle to open");
            var closedAt = Time.realtimeSinceStartup;
            var shrink = vfx.ShrinkSeconds;
            vfx.Close();
            yield return WaitUntil(() => vfx.Phase == RespawnCirclePhase.Done, "the shrink to end");
            vfx.enabled = false;
            var disabledAt = Time.realtimeSinceStartup;
            yield return WaitUntil(() => _go == null, "the engine timer to remove the circle");
            var now = Time.realtimeSinceStartup;
            Assert.LessOrEqual(now - disabledAt, ParticleLifetime + Margin, "removed promptly after the drain");
            Assert.LessOrEqual(now - closedAt, shrink + ParticleLifetime + Margin, "removed promptly after the close");
        }
    }
}

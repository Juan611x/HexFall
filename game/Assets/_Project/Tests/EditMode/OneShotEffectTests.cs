using System.Collections.Generic;
using HexFall.Player;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // A one-shot impact prefab removes itself once its particles are done, or at a hard cap.
    public class OneShotEffectTests
    {
        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private (OneShotEffect fx, ParticleSystem ps) NewFx()
        {
            var go = new GameObject("Fx");
            _made.Add(go);
            var fx = go.AddComponent<OneShotEffect>();
            var child = new GameObject("Burst");
            child.transform.SetParent(go.transform, false);
            var ps = child.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = 5f;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return (fx, ps);
        }

        [Test]
        public void It_stays_while_particles_are_alive()
        {
            var (fx, ps) = NewFx();
            ps.Emit(3);
            var go = fx.gameObject;
            fx.Advance(0.1f);
            Assert.IsTrue(go != null);
        }

        [Test]
        public void It_is_destroyed_when_no_particles_are_left_and_nothing_is_emitting()
        {
            var (fx, ps) = NewFx();
            ps.Emit(3);
            var go = fx.gameObject;
            fx.Advance(0.1f);
            ps.Clear();
            ps.Stop();
            fx.Advance(0.1f);
            Assert.IsTrue(go == null);
        }

        [Test]
        public void A_system_that_is_still_emitting_keeps_it_alive_even_with_no_particles()
        {
            var (fx, ps) = NewFx();
            ps.Play();
            ps.Clear();
            var go = fx.gameObject;
            Assert.IsTrue(ps.isEmitting, "setup");
            fx.Advance(0.1f);
            Assert.IsTrue(go != null);
        }

        [Test]
        public void It_is_destroyed_at_the_cap_even_if_particles_remain()
        {
            var (fx, ps) = NewFx();
            fx.maxSeconds = 2f;
            ps.Emit(3);
            var go = fx.gameObject;
            fx.Advance(1.5f);
            Assert.IsTrue(go != null, "not before the cap");
            fx.Advance(0.6f);
            Assert.IsTrue(go == null);
        }

        [Test]
        public void A_bad_dt_is_ignored()
        {
            var (fx, ps) = NewFx();
            fx.maxSeconds = 1f;
            ps.Emit(3);
            var go = fx.gameObject;
            fx.Advance(float.NaN);
            fx.Advance(float.PositiveInfinity);
            fx.Advance(-9f);
            Assert.AreEqual(0f, fx.Elapsed, 1e-6f);
            Assert.IsTrue(go != null);
        }
    }
}

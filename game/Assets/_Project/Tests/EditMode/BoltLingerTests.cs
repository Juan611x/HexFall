using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // A bolt that ends its flight keeps its world-space trail fading in place before it returns to the pool.
    public class BoltLingerTests
    {
        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            BoltPool.Clear();
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private T Track<T>(T o) where T : Object
        {
            _made.Add(o);
            return o;
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(target, value);

        private class Rig
        {
            public Bolt Bolt;
            public MeshRenderer Body;
            public ParticleSystem Trail;
            public ParticleSystem Aura;
            public TrailRenderer TrailRenderer;
        }

        private ParticleSystem NewParticles(Bolt bolt, string name, ParticleSystemSimulationSpace space)
        {
            var go = Track(new GameObject(name));
            go.transform.SetParent(bolt.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = space;
            main.loop = true;
            main.startLifetime = 5f;
            return ps;
        }

        // A pooled-style bolt: a body, a world-space trail and a local-space aura (the rock/fire prefab shape).
        private Rig NewRig(bool worldTrail = true, bool trailRenderer = false)
        {
            var go = Track(new GameObject("Bolt"));
            var rig = new Rig { Bolt = go.AddComponent<Bolt>() };
            rig.Body = go.AddComponent<MeshRenderer>();
            if (worldTrail) rig.Trail = NewParticles(rig.Bolt, "Trail", ParticleSystemSimulationSpace.World);
            rig.Aura = NewParticles(rig.Bolt, "Aura", ParticleSystemSimulationSpace.Local);
            if (trailRenderer) rig.TrailRenderer = go.AddComponent<TrailRenderer>();
            var prefab = Track(new GameObject("Prefab")).AddComponent<Bolt>();
            rig.Bolt.PoolKey = prefab;
            return rig;
        }

        private static SpellDefinition.ProjectileSettings Short() => new SpellDefinition.ProjectileSettings
        {
            speed = 10f, weight = 0f, drag = 0f, curveDegreesPerSecond = 0f, sizeScale = 1f, lifetimeSeconds = 0.1f,
        };

        private static void Launch(Rig rig) => rig.Bolt.Launch(null, Vector3.forward, Short(), 1, null);

        // Flies past the lifetime, then one more frame ends the flight.
        private static void EndFlight(Rig rig)
        {
            rig.Bolt.Advance(0.2f);
            rig.Bolt.Advance(0.01f);
        }

        private static void Seed(Rig rig)
        {
            rig.Trail.Emit(5);
            rig.Aura.Emit(5);
            Assert.AreEqual(5, rig.Trail.particleCount, "setup: trail particles");
            Assert.AreEqual(5, rig.Aura.particleCount, "setup: aura particles");
        }

        [Test]
        public void ABoltWithALiveWorldTrailLingersInsteadOfGoingBackToThePool()
        {
            var rig = NewRig();
            Launch(rig);
            Seed(rig);

            EndFlight(rig);

            Assert.IsTrue(rig.Bolt.IsLingering);
            Assert.IsTrue(rig.Bolt.gameObject.activeSelf, "not pooled yet");
            Assert.IsFalse(rig.Body.enabled, "the body is hidden");
            Assert.IsFalse(rig.Trail.isEmitting, "the trail stops emitting");
            Assert.AreEqual(5, rig.Trail.particleCount, "but keeps its particles");
            Assert.AreEqual(0, rig.Aura.particleCount, "the local aura is cleared");
            Assert.IsFalse(rig.Aura.isPlaying);
        }

        [Test]
        public void ALingeringBoltDoesNotMoveOrHitAnything()
        {
            var rig = NewRig();
            Launch(rig);
            Seed(rig);
            var wall = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            wall.transform.position = new Vector3(0f, 0f, 3f);
            EndFlight(rig);
            var at = rig.Bolt.transform.position;
            Physics.SyncTransforms();

            rig.Bolt.Advance(0.05f);
            rig.Bolt.Advance(0.05f);

            Assert.AreEqual(at, rig.Bolt.transform.position, "no movement");
            Assert.IsTrue(rig.Bolt.IsLingering, "still lingering, no hit ended it");
        }

        [Test]
        public void ALingeringBoltIsReleasedOnceItsTrailIsGone()
        {
            var rig = NewRig();
            Launch(rig);
            Seed(rig);
            EndFlight(rig);

            rig.Trail.Clear(true);
            rig.Bolt.Advance(0.01f);

            Assert.IsFalse(rig.Bolt.gameObject.activeSelf, "back in the pool");
            Assert.IsFalse(rig.Bolt.IsLingering);
        }

        [Test]
        public void TheSafetyCapReleasesALingeringBoltEvenWithParticlesLeft()
        {
            var rig = NewRig();
            Set(rig.Bolt, "maxLingerSeconds", 0.5f);
            Launch(rig);
            Seed(rig);
            EndFlight(rig);

            rig.Bolt.Advance(0.3f);
            Assert.IsTrue(rig.Bolt.gameObject.activeSelf, "under the cap it keeps lingering");
            Assert.Greater(rig.Trail.particleCount, 0, "with particles still there");
            rig.Bolt.Advance(0.3f);

            Assert.IsFalse(rig.Bolt.gameObject.activeSelf, "the cap pooled it");
        }

        [Test]
        public void ABoltWithNothingToLingerForReleasesAtOnce()
        {
            var rig = NewRig(worldTrail: false);
            Launch(rig);
            rig.Aura.Emit(3);

            EndFlight(rig);

            Assert.IsFalse(rig.Bolt.gameObject.activeSelf);
            Assert.IsFalse(rig.Bolt.IsLingering);
        }

        [Test]
        public void AWorldTrailWithNoParticlesLeftReleasesAtOnce()
        {
            var rig = NewRig();
            Launch(rig);

            EndFlight(rig);

            Assert.IsFalse(rig.Bolt.gameObject.activeSelf);
            Assert.IsFalse(rig.Bolt.IsLingering);
        }

        [Test]
        public void ATrailRendererWithPointsLingersWithoutEmitting()
        {
            var rig = NewRig(worldTrail: false, trailRenderer: true);
            Launch(rig);
            rig.TrailRenderer.AddPosition(Vector3.zero);
            rig.TrailRenderer.AddPosition(Vector3.forward);
            Assert.Greater(rig.TrailRenderer.positionCount, 0, "setup: the trail has points");

            EndFlight(rig);

            Assert.IsTrue(rig.Bolt.IsLingering);
            Assert.IsTrue(rig.Bolt.gameObject.activeSelf);
            Assert.IsFalse(rig.TrailRenderer.emitting);
            Assert.Greater(rig.TrailRenderer.positionCount, 0, "keeps its points to fade");
            Assert.IsFalse(rig.Body.enabled);
        }

        [Test]
        public void ATrailRendererThatDrainedReleasesTheLingeringBolt()
        {
            var rig = NewRig(worldTrail: false, trailRenderer: true);
            Launch(rig);
            rig.TrailRenderer.AddPosition(Vector3.zero);
            EndFlight(rig);

            rig.TrailRenderer.Clear();
            rig.Bolt.Advance(0.01f);

            Assert.IsFalse(rig.Bolt.gameObject.activeSelf);
        }

        [Test]
        public void RelaunchingALingeredBoltMakesItWholeAgain()
        {
            var rig = NewRig(trailRenderer: true);
            Launch(rig);
            Seed(rig);
            rig.TrailRenderer.AddPosition(Vector3.zero);
            EndFlight(rig);
            Assert.IsTrue(rig.Bolt.IsLingering, "setup");

            Launch(rig);

            Assert.IsFalse(rig.Bolt.IsLingering);
            Assert.IsTrue(rig.Body.enabled, "the body is back");
            Assert.IsTrue(rig.TrailRenderer.emitting, "the trail emits again");
            Assert.AreEqual(0, rig.TrailRenderer.positionCount, "and starts clean");
            Assert.AreEqual(0, rig.Trail.particleCount);
            Assert.IsTrue(rig.Trail.isPlaying);
            Assert.IsTrue(rig.Aura.isPlaying);
        }

        [Test]
        public void ARendererThePrefabShipsDisabledStaysDisabledAcrossLaunchesAndLingering()
        {
            var rig = NewRig();
            var extra = Track(new GameObject("Hidden")).AddComponent<MeshRenderer>();
            extra.transform.SetParent(rig.Bolt.transform, false);
            extra.enabled = false;

            Launch(rig);
            Assert.IsFalse(extra.enabled, "a renderer disabled on purpose stays off after Launch");

            Seed(rig);
            EndFlight(rig);
            Assert.IsTrue(rig.Bolt.IsLingering, "setup");
            Launch(rig);

            Assert.IsFalse(extra.enabled, "and stays off after a linger and relaunch");
            Assert.IsTrue(rig.Body.enabled, "while the normal body is back");
        }

        [Test]
        public void ARelaunchedBoltFliesAgainAfterLingering()
        {
            var rig = NewRig();
            Launch(rig);
            Seed(rig);
            EndFlight(rig);

            Launch(rig);
            var from = rig.Bolt.transform.position;
            rig.Bolt.Advance(0.05f);

            Assert.AreNotEqual(from, rig.Bolt.transform.position);
        }
    }
}

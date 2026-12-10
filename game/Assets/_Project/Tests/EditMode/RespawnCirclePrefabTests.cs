using System.Linq;
using HexFall.World.RuneCircles;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The respawn circle prefab: visual only (no trigger, audio or effects), white, rising particles that stay in the world.
    public class RespawnCirclePrefabTests
    {
        private const string Path = "Assets/_Project/Prefabs/RuneCircles/RespawnCircle.prefab";
        private const string Materials = "Assets/_Project/VFX/RuneCircles/Materials";

        private static GameObject Prefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            Assert.IsNotNull(prefab, $"{Path} not found.");
            return prefab;
        }

        private static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Materials}/{name}.mat");

        [Test]
        public void HasTheVfxComponentAndNoGameplayBehaviour()
        {
            var prefab = Prefab();
            Assert.IsNotNull(prefab.GetComponent<RespawnCircleVfx>());
            Assert.IsNull(prefab.GetComponentInChildren<RuneCircle>(true));
            Assert.IsNull(prefab.GetComponentInChildren<RuneCircleAudio>(true));
            Assert.AreEqual(0, prefab.GetComponentsInChildren<IRuneCircleEffect>(true).Length);
            Assert.AreEqual(0, prefab.GetComponentsInChildren<Collider>(true).Length, "Visual only: no collider or trigger.");
            Assert.AreEqual(0, prefab.GetComponentsInChildren<AudioSource>(true).Length);
        }

        [Test]
        public void HasCircleSparksAndEmbersChildren()
        {
            CollectionAssert.AreEquivalent(
                new[] { "Circle", "Sparks", "Embers" },
                Prefab().transform.Cast<Transform>().Select(t => t.name).ToArray());
        }

        [Test]
        public void UsesTheWhiteRespawnMaterials()
        {
            var prefab = Prefab();
            Assert.AreEqual(Mat("M_RuneCircle_Respawn"), prefab.transform.Find("Circle").GetComponent<MeshRenderer>().sharedMaterial);
            Assert.AreEqual(Mat("M_RuneSparks_Respawn"), prefab.transform.Find("Sparks").GetComponent<ParticleSystemRenderer>().sharedMaterial);
            Assert.AreEqual(Mat("M_RuneEmbers_Respawn"), prefab.transform.Find("Embers").GetComponent<ParticleSystemRenderer>().sharedMaterial);
        }

        [TestCase("Sparks")]
        [TestCase("Embers")]
        public void ParticlesAreWhiteStayInTheWorldAndScaleWithTheCircle(string child)
        {
            var ps = Prefab().transform.Find(child).GetComponent<ParticleSystem>();
            var main = ps.main;
            Assert.AreEqual(ParticleSystemSimulationSpace.World, main.simulationSpace, "The effect must not follow its object.");
            Assert.AreEqual(ParticleSystemScalingMode.Hierarchy, main.scalingMode, "Particles scale with the circle.");
            Assert.IsFalse(main.playOnAwake, "Particles start when the circle opens.");
            var color = main.startColor.color;
            Assert.Greater(Mathf.Min(color.r, color.g, color.b), 0.85f, "Start color reads white.");
        }

        [TestCase("Sparks")]
        [TestCase("Embers")]
        public void ParticlesRiseUpward(string child)
        {
            var t = Prefab().transform.Find(child);
            var ps = t.GetComponent<ParticleSystem>();
            Assert.Greater(Vector3.Dot(t.forward, Vector3.up), 0.99f, "The emitter's forward axis points up.");
            var v = ps.velocityOverLifetime;
            Assert.IsTrue(v.enabled);
            Assert.Greater(v.z.constantMin + v.z.constantMax, 0f, "Local forward velocity lifts the particles.");
        }

        // A wizard is 1.8 m tall; the rising particles must reach at least its head on the open circle.
        [TestCase("Sparks")]
        [TestCase("Embers")]
        public void ParticlesRiseAtLeastToTheWizardsHead(string child)
        {
            const float headHeight = 1.8f;
            var prefab = Prefab();
            var main = prefab.transform.Find(child).GetComponent<ParticleSystem>().main;
            var v = prefab.transform.Find(child).GetComponent<ParticleSystem>().velocityOverLifetime;
            float Mid(ParticleSystem.MinMaxCurve c) => c.mode == ParticleSystemCurveMode.TwoConstants
                ? (c.constantMin + c.constantMax) * 0.5f
                : c.constant;
            float typicalRise = (Mid(main.startSpeed) + Mid(v.z)) * Mid(main.startLifetime)
                * prefab.GetComponent<RespawnCircleVfx>().Radius;
            Assert.GreaterOrEqual(typicalRise, headHeight, $"{child} particles stop at {typicalRise:0.00} m.");
        }

        [Test]
        public void TheCircleSitsJustAboveTheFloorSoItDoesNotZFightWithIt()
        {
            // The ground decal is opaque-queue geometry: coplanar with the floor it would be hidden by it.
            var circle = Prefab().transform.Find("Circle");
            Assert.AreEqual(0.02f, circle.localPosition.y, 1e-4f);
            Assert.AreEqual(0f, circle.localPosition.x);
            Assert.AreEqual(0f, circle.localPosition.z);
        }

        [Test]
        public void EverythingIsOnTheIgnoreRaycastLayer()
        {
            foreach (var t in Prefab().GetComponentsInChildren<Transform>(true))
                Assert.AreEqual(2, t.gameObject.layer, t.name);
        }
    }
}

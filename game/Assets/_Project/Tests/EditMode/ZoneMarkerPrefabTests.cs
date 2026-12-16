using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The zone marker prefab: a white beacon (circle, tall light streaks, soft column, silver motes), visual only.
    public class ZoneMarkerPrefabTests
    {
        private const string Path = "Assets/_Project/Prefabs/RuneCircles/ZoneMarker.prefab";
        private const string Materials = "Assets/_Project/VFX/RuneCircles/Materials";
        private const string CircleTexture = "Assets/_Project/VFX/RuneCircles/Textures/T_ZoneMarker_Circle.png";

        private static GameObject Prefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            Assert.IsNotNull(prefab, $"{Path} not found.");
            return prefab;
        }

        private static ParticleSystem Ps(string child) => Prefab().transform.Find(child).GetComponent<ParticleSystem>();

        private static float Mid(ParticleSystem.MinMaxCurve c) => c.mode == ParticleSystemCurveMode.TwoConstants
            ? (c.constantMin + c.constantMax) * 0.5f
            : c.constant;

        [Test]
        public void HasCircleBeamsColumnSilverMotesAndSilverStarsChildren()
        {
            CollectionAssert.AreEquivalent(
                new[] { "Circle", "Beams", "Column", "SilverMotes", "SilverStars" },
                Prefab().transform.Cast<Transform>().Select(t => t.name).ToArray());
        }

        [Test]
        public void IsVisualOnly()
        {
            var prefab = Prefab();
            Assert.AreEqual(0, prefab.GetComponentsInChildren<Collider>(true).Length, "No collider or trigger.");
            Assert.AreEqual(0, prefab.GetComponentsInChildren<AudioSource>(true).Length);
            Assert.AreEqual(0, prefab.GetComponentsInChildren<Light>(true).Length);
            var scripts = prefab.GetComponentsInChildren<MonoBehaviour>(true);
            Assert.AreEqual(0, scripts.Length, "No scripts: the marker is pure decoration.");
        }

        [Test]
        public void CircleUsesTheRuneCircleShaderWithTheZoneMarkerTexture()
        {
            var renderer = Prefab().transform.Find("Circle").GetComponent<MeshRenderer>();
            var material = renderer.sharedMaterial;
            Assert.IsNotNull(material);
            Assert.AreEqual("Shader Graphs/SG_RuneCircle", material.shader.name);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(CircleTexture);
            Assert.IsNotNull(texture);
            var used = material.GetTexturePropertyNames().Select(material.GetTexture).Contains(texture);
            Assert.IsTrue(used, "The circle material samples T_ZoneMarker_Circle.");
        }

        [Test]
        public void NothingCastsOrReceivesShadows()
        {
            foreach (var r in Prefab().GetComponentsInChildren<Renderer>(true))
            {
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, r.name);
                Assert.IsFalse(r.receiveShadows, r.name);
            }
        }

        [Test]
        public void EverythingIsOnTheIgnoreRaycastLayer()
        {
            foreach (var t in Prefab().GetComponentsInChildren<Transform>(true))
                Assert.AreEqual(2, t.gameObject.layer, t.name);
        }

        [TestCase("Beams")]
        [TestCase("Column")]
        [TestCase("SilverMotes")]
        [TestCase("SilverStars")]
        public void ParticlesLoopAndPlayOnAwake(string child)
        {
            var main = Ps(child).main;
            Assert.IsTrue(main.loop);
            Assert.IsTrue(main.playOnAwake);
            Assert.AreEqual(ParticleSystemSimulationSpace.World, main.simulationSpace);
        }

        [TestCase("Beams", 110)]
        [TestCase("Column", 20)]
        [TestCase("SilverMotes", 280)]
        [TestCase("SilverStars", 130)]
        public void ParticleCountsStayWithinTheWebGlBudget(string child, int budget)
        {
            Assert.LessOrEqual(Ps(child).main.maxParticles, budget);
        }

        [Test]
        public void TotalMaxParticlesStayUnderFiveHundredFifty()
        {
            var total = Prefab().GetComponentsInChildren<ParticleSystem>(true).Sum(p => p.main.maxParticles);
            Assert.LessOrEqual(total, 550);
        }

        [TestCase("Beams", 48f)]
        [TestCase("SilverMotes", 40f)]
        [TestCase("SilverStars", 15f)]
        public void ParticlesAreDenseEnough(string child, float floor)
        {
            Assert.GreaterOrEqual(Mid(Ps(child).emission.rateOverTime), floor);
        }

        [TestCase("Beams", 12f)]
        [TestCase("SilverMotes", 12f)]
        [TestCase("SilverStars", 10f)]
        public void ParticlesRiseHigh(string child, float minRise)
        {
            var t = Prefab().transform.Find(child);
            Assert.Greater(Vector3.Dot(t.forward, Vector3.up), 0.99f, "The emitter's forward axis points up.");
            var main = Ps(child).main;
            float rise = Mid(main.startSpeed) * Mid(main.startLifetime);
            Assert.GreaterOrEqual(rise, minRise, $"{child} stop at {rise:0.0} m.");
        }

        [Test]
        public void BeamsAreStretchedAdditiveStreaksThatFadeOut()
        {
            var r = Prefab().transform.Find("Beams").GetComponent<ParticleSystemRenderer>();
            Assert.AreEqual(ParticleSystemRenderMode.Stretch, r.renderMode);
            Assert.AreEqual("Assets/_Project/VFX/RuneCircles/Materials/M_ZoneMarker_Beam.mat", AssetDatabase.GetAssetPath(r.sharedMaterial));
            var col = Ps("Beams").colorOverLifetime;
            Assert.IsTrue(col.enabled);
            var alphas = col.color.gradient.alphaKeys;
            Assert.Less(alphas[alphas.Length - 1].alpha, 0.01f, "Streaks end transparent.");
        }

        [Test]
        public void MotesAreSilverNotWhite()
        {
            var start = Ps("SilverMotes").main.startColor;
            Assert.AreEqual(ParticleSystemGradientMode.RandomColor, start.mode);
            var keys = start.gradient.colorKeys;
            Assert.GreaterOrEqual(keys.Length, 3, "Several silver tones.");
            foreach (var k in keys)
            {
                var c = k.color;
                Assert.That(Mathf.Min(c.r, c.g, c.b), Is.GreaterThan(0.45f), "Bright enough to read as silver.");
                Assert.That(Mathf.Max(c.r, c.g, c.b), Is.LessThan(0.95f), "Not pure white.");
                Assert.That(c.b - c.r, Is.InRange(0f, 0.15f), "Cool grey, barely blue.");
            }
        }

        [Test]
        public void MotesGlintThroughTheirLifetime()
        {
            Assert.IsTrue(Ps("SilverMotes").sizeOverLifetime.enabled, "Size flicker gives the glint.");
        }

        private const string StarTexture = "Assets/_Project/VFX/RuneCircles/Textures/T_ZoneMarker_Star.png";

        [Test]
        public void StarsUseTheStarMaterialWithTheStarTexture()
        {
            var r = Prefab().transform.Find("SilverStars").GetComponent<ParticleSystemRenderer>();
            Assert.AreEqual(Materials + "/M_ZoneMarker_Star.mat", AssetDatabase.GetAssetPath(r.sharedMaterial));
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(StarTexture);
            Assert.IsNotNull(texture);
            Assert.AreEqual(texture, r.sharedMaterial.GetTexture("_BaseMap"));
        }

        [Test]
        public void StarsAreSilverAndBiggerThanMotesSoTheSpikesRead()
        {
            var stars = Ps("SilverStars").main;
            Assert.AreEqual(ParticleSystemGradientMode.RandomColor, stars.startColor.mode);
            foreach (var k in stars.startColor.gradient.colorKeys)
            {
                var c = k.color;
                Assert.That(Mathf.Min(c.r, c.g, c.b), Is.GreaterThan(0.45f));
                Assert.That(c.b - c.r, Is.InRange(0f, 0.15f));
            }
            Assert.GreaterOrEqual(Mid(stars.startSize), 0.15f);
            Assert.Greater(Mid(stars.startSize), Mid(Ps("SilverMotes").main.startSize));
        }

        [Test]
        public void StarsTwinkle()
        {
            Assert.IsTrue(Ps("SilverStars").sizeOverLifetime.enabled);
            Assert.IsTrue(Ps("SilverStars").colorOverLifetime.enabled);
        }
    }
}
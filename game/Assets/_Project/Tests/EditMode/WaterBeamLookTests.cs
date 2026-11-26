using HexFall.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The water beam look (PSX style) on the PlayerWizard's SpellBeam: a core cylinder drawn with the flowing
    // water shader, a wider translucent sheath around it, droplets falling off along the beam and a splash at the
    // end that SpellBeam turns on only while the beam hits something. Generated low-res textures; WebGL safe.
    public class WaterBeamLookTests
    {
        private const string WizardPath = "Assets/_Project/Prefabs/Characters/PlayerWizard.prefab";
        private const string Root = "Assets/_Project/VFX/WaterBeam";
        private const string ShaderPath = Root + "/Shaders/WaterBeam.shader";
        private const string StreaksPath = Root + "/Textures/T_WaterStreaks.png";
        private const string DropsPath = Root + "/Textures/T_WaterDrops.png";

        private static SpellBeam Beam()
        {
            var wizard = AssetDatabase.LoadAssetAtPath<GameObject>(WizardPath);
            Assert.IsNotNull(wizard);
            var beam = wizard.GetComponentInChildren<SpellBeam>(true);
            Assert.IsNotNull(beam);
            return beam;
        }

        private static Transform Pivot() =>
            (Transform)new SerializedObject(Beam()).FindProperty("pivot").objectReferenceValue;

        private static Transform PivotChild(string name)
        {
            var child = Pivot().Find(name);
            Assert.IsNotNull(child, $"the beam pivot has no {name}");
            return child;
        }

        [TestCase(StreaksPath)]
        [TestCase(DropsPath)]
        public void Water_textures_are_low_res_and_point_filtered(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Assert.IsNotNull(importer, path);
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.IsFalse(importer.mipmapEnabled);
            Assert.IsTrue(importer.alphaIsTransparency);
            Assert.LessOrEqual(AssetDatabase.LoadAssetAtPath<Texture2D>(path).width, 64);
        }

        [Test]
        public void Core_is_drawn_with_the_flowing_water_shader()
        {
            var visual = (Renderer)new SerializedObject(Beam()).FindProperty("visual").objectReferenceValue;
            var material = visual.sharedMaterial;
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath), material.shader);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Texture2D>(StreaksPath), material.GetTexture("_StreakTex"));
        }

        // Play-test feedback: the beam read as too see-through. The core is alpha-blended (it covers what is behind
        // it) and has a water body between the streaks; the sheath keeps a lighter body.
        [Test]
        public void Core_is_mostly_opaque_water_and_the_sheath_has_some_body()
        {
            var visual = (Renderer)new SerializedObject(Beam()).FindProperty("visual").objectReferenceValue;
            var core = visual.sharedMaterial;
            Assert.AreEqual((float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha, core.GetFloat("_DstBlend"), "covers the background");
            Assert.GreaterOrEqual(core.GetFloat("_BodyOpacity"), 0.6f);
            var sheath = PivotChild("Sheath").GetComponent<Renderer>().sharedMaterial;
            Assert.That(sheath.GetFloat("_BodyOpacity"), Is.InRange(0.1f, core.GetFloat("_BodyOpacity")));
        }

        [Test]
        public void Sheath_wraps_the_core_wider_and_fainter()
        {
            var core = PivotChild("Cylinder");
            var sheath = PivotChild("Sheath");
            Assert.Greater(sheath.localScale.x, core.localScale.x, "wider than the core");
            var coreMaterial = core.GetComponent<Renderer>().sharedMaterial;
            var sheathMaterial = sheath.GetComponent<Renderer>().sharedMaterial;
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath), sheathMaterial.shader);
            Assert.AreNotEqual(coreMaterial, sheathMaterial);
            Assert.Less(sheathMaterial.GetColor("_BaseColor").a, 0.8f, "translucent");
        }

        [Test]
        public void Droplets_fall_off_along_the_beam()
        {
            var ps = PivotChild("Droplets").GetComponent<ParticleSystem>();
            Assert.IsNotNull(ps);
            Assert.AreEqual(ParticleSystemSimulationSpace.World, ps.main.simulationSpace);
            Assert.AreEqual(ParticleSystemScalingMode.Shape, ps.main.scalingMode, "the stretched pivot scales the emitter, not the drops");
            Assert.Greater(ps.main.gravityModifier.constant, 0f, "drops fall");
            AssertDropsFlipbook(ps);
        }

        [Test]
        public void Splash_sits_at_the_beam_end_and_starts_off()
        {
            var splash = (ParticleSystem)new SerializedObject(Beam()).FindProperty("endSplash").objectReferenceValue;
            Assert.IsNotNull(splash, "SpellBeam drives the end splash");
            Assert.AreEqual(Pivot(), splash.transform.parent);
            Assert.AreEqual(1f, splash.transform.localPosition.z, 1e-3f, "at the end of the beam");
            Assert.Less(Vector3.Dot(splash.transform.forward, Pivot().forward), 0f, "sprays back toward the caster");
            Assert.IsFalse(splash.emission.enabled, "only emits while the beam hits something");
            Assert.AreEqual(ParticleSystemScalingMode.Shape, splash.main.scalingMode);
            AssertDropsFlipbook(splash);
        }

        private static void AssertDropsFlipbook(ParticleSystem ps)
        {
            var sheet = ps.textureSheetAnimation;
            Assert.IsTrue(sheet.enabled);
            Assert.AreEqual(4, sheet.numTilesX);
            Assert.AreEqual(1, sheet.numTilesY);
            var material = ps.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Texture2D>(DropsPath), material.mainTexture);
            Assert.IsFalse(material.IsKeywordEnabled("_SOFTPARTICLES_ON"), "soft particles need the depth texture");
        }
    }
}

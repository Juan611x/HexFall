using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The fire impact: the fireball disintegrates into a flash, flame flakes and embers, and leaves a burn mark
    // (soot with glowing embers) on the surface. Impacts are spawned with forward = surface normal (HitEffectPlan).
    public class FireImpactTests
    {
        private const string Textures = "Assets/_Project/VFX/Impacts/Textures";
        private const string ImpactPath = "Assets/_Project/Prefabs/Combat/Impacts/FX_FireImpact.prefab";
        private const string MarkPath = "Assets/_Project/Prefabs/Combat/Impacts/Mark_Burn.prefab";
        private const string SpellPath = "Assets/_Project/Spells/Spell_Fire.asset";

        private static GameObject Load(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, $"{path} not found.");
            return prefab;
        }

        private static ParticleSystem Particles(GameObject root, string name)
        {
            var child = root.transform.Find(name);
            Assert.IsNotNull(child, $"{root.name} has no {name} child.");
            var ps = child.GetComponent<ParticleSystem>();
            Assert.IsNotNull(ps, $"{name} has no ParticleSystem.");
            return ps;
        }

        [TestCase("T_BurnMark.png")]
        [TestCase("T_BurnEmbers.png")]
        [TestCase("T_DentMark.png")]
        [TestCase("T_MagicCrack.png")]
        public void Mark_textures_are_imported_psx_style(string file)
        {
            var path = Textures + "/" + file;
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>(path), $"{file} not found.");
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.IsFalse(importer.mipmapEnabled);
            Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapMode, "a mark must not bleed its opposite edge");
            Assert.IsTrue(importer.alphaIsTransparency);
        }

        [Test]
        public void Impact_is_a_one_shot_that_cleans_itself_up()
        {
            var impact = Load(ImpactPath);
            Assert.IsNotNull(impact.GetComponent<OneShotEffect>());
            foreach (var name in new[] { "Flash", "Flakes", "Embers" })
            {
                var ps = Particles(impact, name);
                Assert.IsFalse(ps.main.loop, $"{name} must not loop");
                Assert.IsTrue(ps.main.playOnAwake, $"{name} must play when spawned");
                Assert.Greater(ps.emission.burstCount, 0, $"{name} bursts at once");
                Assert.AreEqual(ParticleSystemSimulationSpace.World, ps.main.simulationSpace);
            }
        }

        [Test]
        public void Flakes_fly_off_the_surface_and_use_the_fire_flipbook()
        {
            var flakes = Particles(Load(ImpactPath), "Flakes");
            Assert.AreEqual(ParticleSystemShapeType.Cone, flakes.shape.shapeType, "a cone along +Z, the surface normal");
            Assert.Greater(flakes.main.startSpeed.constantMax, 1f);
            Assert.IsTrue(flakes.textureSheetAnimation.enabled);
            Assert.AreEqual(12, flakes.textureSheetAnimation.numTilesX);
            Assert.AreEqual(11, flakes.textureSheetAnimation.numTilesY);
            var embers = Particles(Load(ImpactPath), "Embers");
            Assert.Greater(embers.main.gravityModifier.constantMax, 0f, "embers fall back");
        }

        [Test]
        public void Burn_mark_is_a_surface_mark_of_its_own_kind()
        {
            var mark = Load(MarkPath).GetComponent<SurfaceMark>();
            Assert.IsNotNull(mark);
            Assert.AreEqual("burn", mark.kind);
            Assert.Greater(mark.holdSeconds, 0f);
            Assert.Greater(mark.fadeSeconds, 0f);
        }

        [TestCase("Soot", "T_BurnMark")]
        [TestCase("Embers", "T_BurnEmbers")]
        public void Burn_layers_lie_on_the_surface_facing_out(string layer, string texture)
        {
            var root = Load(MarkPath).transform;
            var child = root.Find(layer);
            Assert.IsNotNull(child, $"Mark_Burn has no {layer} layer.");
            Assert.IsNull(child.GetComponent<Collider>(), "a mark must not block anything");
            // The built-in quad's front faces -Z; the mark's front must face +Z, out of the surface.
            var front = child.localRotation * Vector3.back;
            Assert.Greater(Vector3.Dot(front, Vector3.forward), 0.99f);
            var renderer = child.GetComponent<MeshRenderer>();
            Assert.IsNotNull(renderer, $"{layer} has no MeshRenderer.");
            var material = renderer.sharedMaterial;
            Assert.IsNotNull(material);
            var map = material.GetTexture("_BaseMap");
            Assert.IsNotNull(map, $"{layer} material has no texture.");
            Assert.AreEqual(texture, map.name);
        }

        [Test]
        public void Embers_glow_over_the_soot()
        {
            var root = Load(MarkPath).transform;
            var embersLayer = root.Find("Embers");
            var sootLayer = root.Find("Soot");
            Assert.IsNotNull(embersLayer, "Mark_Burn has no Embers layer.");
            Assert.IsNotNull(sootLayer, "Mark_Burn has no Soot layer.");
            Assert.Greater(embersLayer.localPosition.z, sootLayer.localPosition.z, "embers sit above");
            var embersRenderer = embersLayer.GetComponent<MeshRenderer>();
            Assert.IsNotNull(embersRenderer, "Embers has no MeshRenderer.");
            var embers = embersRenderer.sharedMaterial;
            Assert.IsNotNull(embers);
            var color = embers.GetColor("_BaseColor");
            Assert.Greater(color.r, color.b, "orange embers");
            Assert.AreEqual(2f, embers.GetFloat("_Blend"), "additive (URP particles blend 2), so they glow");
        }

        [Test]
        public void Fire_spell_spawns_the_impact_and_the_burn()
        {
            var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>(SpellPath);
            Assert.IsNotNull(spell);
            Assert.AreEqual(Load(ImpactPath), spell.Effects.impactEffect);
            Assert.AreEqual(Load(MarkPath), spell.Effects.surfaceDecal);
        }
    }
}

using System.Linq;
using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The rock impact: the rock shatters into low-poly chunks and a dust puff, and leaves a dent with scratch lines on
    // the surface. Impacts are spawned with forward = surface normal (HitEffectPlan).
    public class RockImpactTests
    {
        private const string ImpactPath = "Assets/_Project/Prefabs/Combat/Impacts/FX_RockImpact.prefab";
        private const string MarkPath = "Assets/_Project/Prefabs/Combat/Impacts/Mark_Dent.prefab";
        private const string SpellPath = "Assets/_Project/Spells/Spell_Earth.asset";
        private const string Models = "Assets/_Project/VFX/Projectiles/Models/";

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

        [Test]
        public void Impact_is_a_one_shot_that_cleans_itself_up()
        {
            var impact = Load(ImpactPath);
            Assert.IsNotNull(impact.GetComponent<OneShotEffect>());
            foreach (var name in new[] { "Chunks", "Dust" })
            {
                var ps = Particles(impact, name);
                Assert.IsFalse(ps.main.loop, $"{name} must not loop");
                Assert.IsTrue(ps.main.playOnAwake, $"{name} must play when spawned");
                Assert.Greater(ps.emission.burstCount, 0, $"{name} bursts at once");
                Assert.AreEqual(ParticleSystemSimulationSpace.World, ps.main.simulationSpace);
            }
        }

        [Test]
        public void Chunks_are_the_rock_meshes_thrown_off_and_falling()
        {
            var chunks = Particles(Load(ImpactPath), "Chunks");
            var renderer = chunks.GetComponent<ParticleSystemRenderer>();
            Assert.AreEqual(ParticleSystemRenderMode.Mesh, renderer.renderMode, "low-poly pieces, not sprites");
            var rockMeshes = new[] { "Rock_A", "Rock_B", "Rock_C" }.Select(n =>
            {
                var mesh = AssetDatabase.LoadAllAssetsAtPath(Models + n + ".fbx").OfType<Mesh>().FirstOrDefault();
                Assert.IsNotNull(mesh, $"{n}.fbx has no mesh.");
                return mesh;
            }).ToArray();
            var meshes = new Mesh[renderer.meshCount];
            renderer.GetMeshes(meshes);
            Assert.Greater(meshes.Length, 1, "more than one shape");
            Assert.IsTrue(meshes.All(m => rockMeshes.Contains(m)), "pieces of the same rocks");
            Assert.IsNotNull(renderer.sharedMaterial);
            Assert.AreEqual("M_RockBody", renderer.sharedMaterial.name);
            Assert.Greater(chunks.main.gravityModifier.constantMax, 0.5f, "pieces fall");
            Assert.Less(chunks.main.startSize.constantMax, 0.2f, "pieces are smaller than the rock");
            Assert.IsTrue(chunks.rotationOverLifetime.enabled, "pieces tumble");
        }

        [Test]
        public void Dust_puffs_with_the_dust_flipbook()
        {
            var dust = Particles(Load(ImpactPath), "Dust");
            var renderer = dust.GetComponent<ParticleSystemRenderer>();
            Assert.IsNotNull(renderer.sharedMaterial);
            Assert.AreEqual("M_RockTrail", renderer.sharedMaterial.name);
            Assert.IsTrue(dust.textureSheetAnimation.enabled);
            Assert.AreEqual(5, dust.textureSheetAnimation.numTilesX);
            Assert.AreEqual(5, dust.textureSheetAnimation.numTilesY);
        }

        [Test]
        public void Dent_mark_is_a_surface_mark_of_its_own_kind()
        {
            var mark = Load(MarkPath).GetComponent<SurfaceMark>();
            Assert.IsNotNull(mark);
            Assert.AreEqual("dent", mark.kind);
            Assert.Greater(mark.holdSeconds, 0f);
            Assert.Greater(mark.fadeSeconds, 0f);
        }

        [Test]
        public void Dent_lies_on_the_surface_facing_out()
        {
            var layer = Load(MarkPath).transform.Find("Dent");
            Assert.IsNotNull(layer, "Mark_Dent has no Dent layer.");
            Assert.IsNull(layer.GetComponent<Collider>(), "a mark must not block anything");
            var front = layer.localRotation * Vector3.back;
            Assert.Greater(Vector3.Dot(front, Vector3.forward), 0.99f);
            var renderer = layer.GetComponent<MeshRenderer>();
            Assert.IsNotNull(renderer);
            Assert.IsNotNull(renderer.sharedMaterial);
            var texture = renderer.sharedMaterial.GetTexture("_BaseMap");
            Assert.IsNotNull(texture);
            Assert.AreEqual("T_DentMark", texture.name);
            Assert.AreEqual(0f, renderer.sharedMaterial.GetFloat("_Blend"), "alpha blended: a dent darkens, it does not glow");
        }

        [Test]
        public void Earth_spell_spawns_the_impact_and_the_dent()
        {
            var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>(SpellPath);
            Assert.IsNotNull(spell);
            Assert.AreEqual(Load(ImpactPath), spell.Effects.impactEffect);
            Assert.AreEqual(Load(MarkPath), spell.Effects.surfaceDecal);
        }
    }
}

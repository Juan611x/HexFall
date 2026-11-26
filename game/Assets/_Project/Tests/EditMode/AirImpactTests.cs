using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The air impact: the orb bursts into its motes and wind strokes, and leaves a magic crack glowing in the
    // projectile's pale cyan. Impacts are spawned with forward = surface normal (HitEffectPlan).
    public class AirImpactTests
    {
        private const string ImpactPath = "Assets/_Project/Prefabs/Combat/Impacts/FX_AirImpact.prefab";
        private const string MarkPath = "Assets/_Project/Prefabs/Combat/Impacts/Mark_Crack.prefab";
        private const string SpellPath = "Assets/_Project/Spells/Spell_Base.asset";
        // The air projectile's own tint (Bolt_Air aura and trail start colour).
        private static readonly Color AirTint = new Color(0.8f, 1f, 0.97f);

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

        private static Material MaterialOf(Component c)
        {
            var renderer = c.GetComponent<Renderer>();
            Assert.IsNotNull(renderer, $"{c.name} has no renderer.");
            Assert.IsNotNull(renderer.sharedMaterial, $"{c.name} has no material.");
            return renderer.sharedMaterial;
        }

        // Same hue as the projectile: channels in the same order, cyan (green and blue above red).
        private static void AssertAirHue(Color c, string what)
        {
            Assert.Greater(c.g, c.r, $"{what} is cyan, not white or warm");
            Assert.Greater(c.b, c.r, $"{what} is cyan, not white or warm");
            Assert.AreEqual(AirTint.b / AirTint.g, c.b / c.g, 0.1f, $"{what} keeps the projectile's hue");
        }

        [Test]
        public void Impact_is_a_one_shot_that_cleans_itself_up()
        {
            var impact = Load(ImpactPath);
            Assert.IsNotNull(impact.GetComponent<OneShotEffect>());
            foreach (var name in new[] { "Flash", "Motes", "Strokes" })
            {
                var ps = Particles(impact, name);
                Assert.IsFalse(ps.main.loop, $"{name} must not loop");
                Assert.IsTrue(ps.main.playOnAwake, $"{name} must play when spawned");
                Assert.Greater(ps.emission.burstCount, 0, $"{name} bursts at once");
                Assert.AreEqual(ParticleSystemSimulationSpace.World, ps.main.simulationSpace);
            }
        }

        [Test]
        public void Motes_and_strokes_are_the_projectile_s_own_pieces_in_its_colour()
        {
            var impact = Load(ImpactPath);
            var motes = Particles(impact, "Motes");
            Assert.AreEqual("M_AirAura", MaterialOf(motes).name);
            AssertAirHue(motes.main.startColor.color, "motes");
            Assert.Greater(motes.main.startSpeed.constantMax, 1f, "they burst outwards");

            var strokes = Particles(impact, "Strokes");
            Assert.AreEqual("M_AirTrail", MaterialOf(strokes).name);
            Assert.AreEqual(ParticleSystemRenderMode.Stretch, strokes.GetComponent<ParticleSystemRenderer>().renderMode,
                "streaks along their motion, like the wind trail");
            AssertAirHue(strokes.main.startColor.color, "strokes");
        }

        [Test]
        public void Crack_mark_is_a_surface_mark_of_its_own_kind()
        {
            var mark = Load(MarkPath).GetComponent<SurfaceMark>();
            Assert.IsNotNull(mark);
            Assert.AreEqual("crack", mark.kind);
            Assert.Greater(mark.holdSeconds, 0f);
            Assert.Greater(mark.fadeSeconds, 0f);
        }

        [Test]
        public void Crack_lies_on_the_surface_facing_out_and_glows_in_the_projectile_colour()
        {
            var layer = Load(MarkPath).transform.Find("Crack");
            Assert.IsNotNull(layer, "Mark_Crack has no Crack layer.");
            Assert.IsNull(layer.GetComponent<Collider>(), "a mark must not block anything");
            var front = layer.localRotation * Vector3.back;
            Assert.Greater(Vector3.Dot(front, Vector3.forward), 0.99f);

            var material = MaterialOf(layer);
            var texture = material.GetTexture("_BaseMap");
            Assert.IsNotNull(texture);
            Assert.AreEqual("T_MagicCrack", texture.name);
            Assert.AreEqual(2f, material.GetFloat("_Blend"), "additive, so the crack glows");
            var color = material.GetColor("_BaseColor");
            AssertAirHue(color, "crack");
            Assert.Greater(color.maxColorComponent, 1f, "HDR, brighter than the surface");
        }

        [Test]
        public void Base_spell_spawns_the_impact_and_the_crack()
        {
            var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>(SpellPath);
            Assert.IsNotNull(spell);
            Assert.AreEqual(Load(ImpactPath), spell.Effects.impactEffect);
            Assert.AreEqual(Load(MarkPath), spell.Effects.surfaceDecal);
        }
    }
}

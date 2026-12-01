using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The water impact: where the jet hits, it breaks into a crown of droplets thrown off the surface and a sheet of
    // spray running along it. Water leaves no mark. The beam spawns it on every channel tick (10 per second), so each
    // burst is small and short. Impacts are spawned with forward = surface normal (HitEffectPlan).
    public class WaterImpactTests
    {
        private const string ImpactPath = "Assets/_Project/Prefabs/Combat/Impacts/FX_WaterImpact.prefab";
        private const string SpellPath = "Assets/_Project/Spells/Spell_Water.asset";

        private static GameObject Load(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, $"{path} not found.");
            return prefab;
        }

        private static ParticleSystem Particles(string name)
        {
            var root = Load(ImpactPath);
            var child = root.transform.Find(name);
            Assert.IsNotNull(child, $"{root.name} has no {name} child.");
            var ps = child.GetComponent<ParticleSystem>();
            Assert.IsNotNull(ps, $"{name} has no ParticleSystem.");
            return ps;
        }

        private static string MaterialName(ParticleSystem ps)
        {
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            Assert.IsNotNull(renderer.sharedMaterial, $"{ps.name} has no material.");
            return renderer.sharedMaterial.name;
        }

        [Test]
        public void Impact_is_a_small_one_shot_that_cleans_itself_up()
        {
            Assert.IsNotNull(Load(ImpactPath).GetComponent<OneShotEffect>());
            var total = 0;
            foreach (var name in new[] { "Crown", "Sheet" })
            {
                var ps = Particles(name);
                Assert.IsFalse(ps.main.loop, $"{name} must not loop");
                Assert.IsTrue(ps.main.playOnAwake, $"{name} must play when spawned");
                Assert.Greater(ps.emission.burstCount, 0, $"{name} bursts at once");
                Assert.AreEqual(ParticleSystemSimulationSpace.World, ps.main.simulationSpace);
                Assert.LessOrEqual(ps.main.startLifetime.constantMax, 0.7f, $"{name} is short: a new one comes every tick");
                total += (int)ps.emission.GetBurst(0).count.constantMax;
            }
            Assert.LessOrEqual(total, 16, "ten bursts a second must stay cheap");
        }

        [Test]
        public void Crown_throws_droplets_off_the_surface_that_fall_back()
        {
            var crown = Particles("Crown");
            Assert.AreEqual("M_WaterDrops", MaterialName(crown));
            Assert.AreEqual(ParticleSystemShapeType.Cone, crown.shape.shapeType, "a cone along +Z, the surface normal");
            Assert.Greater(crown.shape.angle, 45f, "the jet breaks wide, not straight back");
            Assert.Greater(crown.main.gravityModifier.constantMax, 0.5f, "droplets fall");
        }

        [Test]
        public void Sheet_spreads_spray_along_the_surface()
        {
            var sheet = Particles("Sheet");
            Assert.AreEqual("M_WaterMist", MaterialName(sheet));
            Assert.AreEqual(ParticleSystemShapeType.Circle, sheet.shape.shapeType, "emits in the surface plane (local XY)");
            Assert.Greater(sheet.main.startSpeed.constantMax, 0.5f, "it runs outwards");
        }

        [Test]
        public void Water_spell_spawns_the_splash_and_leaves_no_mark()
        {
            var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>(SpellPath);
            Assert.IsNotNull(spell);
            Assert.AreEqual(Load(ImpactPath), spell.Effects.impactEffect, "Spell_Water impactEffect is not the splash.");
            Assert.IsNull(spell.Effects.surfaceDecal, "water leaves no mark");
        }
    }
}

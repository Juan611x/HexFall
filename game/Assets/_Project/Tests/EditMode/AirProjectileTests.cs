using System.Linq;
using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The air projectile of the Base spell (PSX style): a small low-poly orb drawn with the wind-shield shader
    // (pixelated Kenney wind twirls), a vortex of air motes around it and a thin trail of wind strokes left behind.
    // Reuses the wind-shield assets; WebGL safe (no soft particles).
    public class AirProjectileTests
    {
        private const string Root = "Assets/_Project/VFX/Projectiles";
        private const string WindRoot = "Assets/_Project/VFX/WindShield";
        private const string PrefabPath = "Assets/_Project/Prefabs/Combat/Bolt_Air.prefab";

        private static GameObject Prefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, "Bolt_Air.prefab not found.");
            return prefab;
        }

        private static Transform Child(string name)
        {
            var child = Prefab().transform.Find(name);
            Assert.IsNotNull(child, $"Bolt_Air has no {name} child.");
            return child;
        }

        private static ParticleSystem Particles(string name)
        {
            var ps = Child(name).GetComponent<ParticleSystem>();
            Assert.IsNotNull(ps, $"{name} has no ParticleSystem.");
            return ps;
        }

        private static Material RendererMaterial(string name) =>
            Particles(name).GetComponent<ParticleSystemRenderer>().sharedMaterial;

        [Test]
        public void Prefab_is_an_untinted_bolt()
        {
            var bolt = Prefab().GetComponent<Bolt>();
            Assert.IsNotNull(bolt);
            Assert.IsFalse(new SerializedObject(bolt).FindProperty("tintWithSpell").boolValue, "the air keeps its own look");
        }

        [Test]
        public void Body_is_a_low_poly_wind_orb_fully_built()
        {
            var body = Child("Body");
            var mesh = body.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsNotNull(mesh);
            Assert.LessOrEqual(mesh.triangles.Length / 3, 120, "low poly");
            var material = body.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.IsNotNull(material);
            Assert.AreEqual(AssetDatabase.LoadMainAssetAtPath(WindRoot + "/Shaders/SG_WindShield.shadergraph"),
                AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GetAssetPath(material.shader)), "the wind-shield shader");
            Assert.AreEqual(1f, material.GetFloat("_Build"), 1e-4f, "the orb is whole, not mid-build");
            Assert.AreNotEqual(AssetDatabase.LoadAssetAtPath<Material>(WindRoot + "/Materials/M_WindShield.mat"), material,
                "its own material, so tuning it never changes the parry shield");
        }

        [Test]
        public void Aura_is_a_vortex_of_air_motes()
        {
            var aura = Particles("Aura");
            Assert.AreEqual(ParticleSystemSimulationSpace.Local, aura.main.simulationSpace);
            Assert.IsTrue(aura.main.loop);
            var sheet = aura.textureSheetAnimation;
            Assert.IsTrue(sheet.enabled);
            Assert.AreEqual(4, sheet.numTilesX);
            Assert.AreEqual(1, sheet.numTilesY);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Texture2D>(WindRoot + "/Textures/T_AirMote.png"), RendererMaterial("Aura").mainTexture);
            var orbit = aura.velocityOverLifetime;
            Assert.IsTrue(orbit.enabled && Mathf.Abs(orbit.orbitalZ.constantMax) > 0f, "the motes swirl around the flight axis");
            var tint = aura.main.startColor.color;
            Assert.GreaterOrEqual(tint.b, tint.r, "cool, airy tint");
        }

        [Test]
        public void Trail_is_thin_wind_strokes_that_fade()
        {
            var trail = Particles("Trail");
            Assert.AreEqual(ParticleSystemSimulationSpace.World, trail.main.simulationSpace);
            Assert.Greater(trail.emission.rateOverDistance.constant, 0f);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Texture2D>(WindRoot + "/Textures/T_AirTrace.png"), RendererMaterial("Trail").mainTexture);
            var gradient = trail.colorOverLifetime.color.gradient;
            Assert.IsTrue(trail.colorOverLifetime.enabled);
            Assert.Greater(gradient.Evaluate(0f).a, 0.4f);
            Assert.Less(gradient.Evaluate(1f).a, 0.05f);
            var bodyDiameter = Child("Body").localScale.x;
            Assert.Less(trail.main.startSize.constantMax, bodyDiameter, "thinner than the orb, so it never hides it");
            Assert.Less(trail.shape.position.z, 0f, "emitted from behind the orb");
        }

        [TestCase("Aura")]
        [TestCase("Trail")]
        public void Particles_avoid_soft_particles(string name)
        {
            Assert.IsFalse(RendererMaterial(name).IsKeywordEnabled("_SOFTPARTICLES_ON"), "soft particles need the depth texture");
        }

        // The particle cap must hold the whole wind trail at the Base spell's launch speed.
        [Test]
        public void Trail_can_hold_the_whole_tail_at_full_speed()
        {
            var trail = Particles("Trail");
            var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>("Assets/_Project/Spells/Spell_Base.asset");
            var needed = spell.Projectile.speed * trail.emission.rateOverDistance.constant * trail.main.startLifetime.constantMax;
            Assert.GreaterOrEqual(trail.main.maxParticles, Mathf.CeilToInt(needed));
        }

        [Test]
        public void Base_spell_fires_the_air_projectile()
        {
            var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>("Assets/_Project/Spells/Spell_Base.asset");
            Assert.AreEqual(Prefab().GetComponent<Bolt>(), spell.ProjectilePrefab);
        }
    }
}

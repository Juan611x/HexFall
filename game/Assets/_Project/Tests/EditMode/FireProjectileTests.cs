using System.Linq;
using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The fire projectile (PSX style): a glowing low-poly fireball body, a yellow flame aura that wraps it and a
    // trail of dying flames left in the world. Built from the derived low-res fire flipbook; WebGL safe (no VFX
    // Graph, no soft particles, which need the depth texture the Mobile quality level does not render).
    public class FireProjectileTests
    {
        private const string Root = "Assets/_Project/VFX/Projectiles";
        private const string PrefabPath = "Assets/_Project/Prefabs/Combat/Bolt_Fire.prefab";
        private const string SheetPath = Root + "/Textures/T_FireSheet.png";
        private const string GreySheetPath = Root + "/Textures/T_FireSheetGrey.png";
        private const int Columns = 12, Rows = 11, Cell = 64;

        private static GameObject Prefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, "Bolt_Fire.prefab not found.");
            return prefab;
        }

        private static Transform Child(string name)
        {
            var child = Prefab().transform.Find(name);
            Assert.IsNotNull(child, $"Bolt_Fire has no {name} child.");
            return child;
        }

        private static ParticleSystem Particles(string name)
        {
            var ps = Child(name).GetComponent<ParticleSystem>();
            Assert.IsNotNull(ps, $"{name} has no ParticleSystem.");
            return ps;
        }

        [Test]
        public void Fire_sheet_has_whole_64_pixel_cells_on_the_12_by_11_grid()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath);
            Assert.IsNotNull(texture, "T_FireSheet.png not found.");
            Assert.AreEqual(Columns * Cell, texture.width);
            Assert.AreEqual(Rows * Cell, texture.height);
            var importer = (TextureImporter)AssetImporter.GetAtPath(SheetPath);
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.IsFalse(importer.mipmapEnabled);
            Assert.AreEqual(TextureImporterNPOTScale.None, importer.npotScale);
            Assert.IsTrue(importer.alphaIsTransparency);
        }

        [Test]
        public void Prefab_is_an_untinted_bolt()
        {
            var bolt = Prefab().GetComponent<Bolt>();
            Assert.IsNotNull(bolt);
            var serialized = new SerializedObject(bolt);
            Assert.IsFalse(serialized.FindProperty("tintWithSpell").boolValue, "the fire keeps its own colours");
        }

        [Test]
        public void Body_is_the_glowing_fireball()
        {
            var body = Child("Body");
            var mesh = AssetDatabase.LoadAllAssetsAtPath(Root + "/Models/Fireball.fbx").OfType<Mesh>().First();
            Assert.AreEqual(mesh, body.GetComponent<MeshFilter>().sharedMesh);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_FireBody.mat"),
                body.GetComponent<MeshRenderer>().sharedMaterial);
        }

        [TestCase("Aura")]
        [TestCase("Trail")]
        public void Flames_play_the_fire_flipbook(string name)
        {
            var ps = Particles(name);
            var sheet = ps.textureSheetAnimation;
            Assert.IsTrue(sheet.enabled);
            Assert.AreEqual(Columns, sheet.numTilesX);
            Assert.AreEqual(Rows, sheet.numTilesY);
            var material = ps.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            Assert.IsNotNull(material);
            // The trail uses the grey copy of the flipbook so its colour over lifetime fully sets the hue.
            var expected = name == "Trail" ? GreySheetPath : SheetPath;
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Texture2D>(expected), material.mainTexture);
            Assert.IsFalse(material.IsKeywordEnabled("_SOFTPARTICLES_ON"), "soft particles need the depth texture");
        }

        [Test]
        public void Grey_fire_sheet_keeps_the_grid_and_has_no_hue()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(GreySheetPath);
            Assert.IsNotNull(texture, "T_FireSheetGrey.png not found.");
            Assert.AreEqual(Columns * Cell, texture.width);
            Assert.AreEqual(Rows * Cell, texture.height);
            var importer = (TextureImporter)AssetImporter.GetAtPath(GreySheetPath);
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.IsFalse(importer.mipmapEnabled);
            Assert.AreEqual(TextureImporterNPOTScale.None, importer.npotScale);
            var path = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), GreySheetPath);
            var image = new Texture2D(2, 2);
            try
            {
                Assert.IsTrue(image.LoadImage(System.IO.File.ReadAllBytes(path)));
                foreach (var p in image.GetPixels32().Where(p => p.a > 32))
                    Assert.IsTrue(p.r == p.g && p.g == p.b, "grey: the trail gradient sets the colour");
            }
            finally { Object.DestroyImmediate(image); }
        }

        [Test]
        public void Aura_wraps_the_body_and_moves_with_it()
        {
            var aura = Particles("Aura");
            Assert.AreEqual(ParticleSystemSimulationSpace.Local, aura.main.simulationSpace);
            Assert.IsTrue(aura.main.loop);
            var tint = aura.main.startColor.color;
            Assert.Greater(tint.g, 0.7f, "yellow: strong green with the red");
            Assert.Less(tint.b, tint.g, "yellow, not white");
        }

        [Test]
        public void Trail_stays_in_the_world_and_fades_out()
        {
            var trail = Particles("Trail");
            Assert.AreEqual(ParticleSystemSimulationSpace.World, trail.main.simulationSpace);
            Assert.Greater(trail.emission.rateOverDistance.constant, 0f, "emits along the path, not per second");
            var fade = trail.colorOverLifetime;
            Assert.IsTrue(fade.enabled);
            var gradient = fade.color.gradient;
            Assert.Greater(gradient.Evaluate(0f).a, 0.5f, "strong next to the projectile");
            Assert.Less(gradient.Evaluate(1f).a, 0.05f, "gone at the end");
        }

        // Play-test feedback: the tail looked the same all along. Next to the fireball it is red, it turns orange
        // in the middle and yellow at the end, where it is faint.
        [Test]
        public void Trail_goes_from_red_through_orange_to_a_faint_yellow()
        {
            var gradient = Particles("Trail").colorOverLifetime.color.gradient;
            float Hue(float t) { Color.RGBToHSV(gradient.Evaluate(t), out var h, out _, out _); return h * 360f; }
            Assert.Less(Hue(0f), 15f, "red next to the projectile");
            Assert.That(Hue(0.5f), Is.InRange(20f, 40f), "orange in the middle");
            Assert.That(Hue(0.9f), Is.InRange(45f, 65f), "yellow at the end");
            Assert.Less(gradient.Evaluate(0.75f).a, gradient.Evaluate(0.25f).a * 0.6f, "the yellow part is faint");
        }

        // At full flight speed (42 m/s, x1.4 when fully charged) the trail emits 16 particles per metre for up to
        // 0.85 s: the cap must hold the whole tail or it is cut short.
        [Test]
        public void Trail_can_hold_the_whole_tail_at_full_speed()
        {
            var trail = Particles("Trail");
            var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>("Assets/_Project/Spells/Spell_Fire.asset");
            var needed = spell.Projectile.speed * 1.4f * trail.emission.rateOverDistance.constant * trail.main.startLifetime.constantMax;
            Assert.GreaterOrEqual(trail.main.maxParticles, Mathf.CeilToInt(needed));
        }

        // Play-test feedback: thick at the start, thin at the end, and a bit thicker than before at the start.
        [Test]
        public void Trail_tapers_from_thick_to_thin()
        {
            var trail = Particles("Trail");
            Assert.GreaterOrEqual(trail.main.startSize.constantMin, 0.2f, "thicker start than the old 0.15");
            var size = trail.sizeOverLifetime;
            Assert.IsTrue(size.enabled);
            var curve = size.size.curve;
            Assert.LessOrEqual(curve.Evaluate(1f), curve.Evaluate(0f) * 0.3f, "thin at the end");
        }

        // Play-test feedback: a wide trail covered the fireball. The flames must stay thinner than the body and start
        // behind it, so the glowing core reads in front of its own trail.
        [Test]
        public void Trail_is_thinner_than_the_body_and_starts_behind_it()
        {
            var trail = Particles("Trail");
            var bodyDiameter = Child("Body").localScale.x;
            Assert.Less(trail.main.startSize.constantMax, bodyDiameter);
            Assert.Less(trail.shape.position.z, 0f, "emitted from behind the fireball");
        }

        [Test]
        public void Fire_spell_fires_the_fire_projectile()
        {
            var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>("Assets/_Project/Spells/Spell_Fire.asset");
            Assert.AreEqual(Prefab().GetComponent<Bolt>(), spell.ProjectilePrefab);
        }
    }
}

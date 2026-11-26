using System.Linq;
using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The rock projectile (PSX style): a tumbling low-poly rock body (one of three variants), a light-brown dust
    // aura around it and a grey dust trail that falls off like soil. Every rock of the Earth burst is its own bolt,
    // so each carries its own trail. Built from the derived low-res dust flipbook; WebGL safe (no soft particles).
    public class RockProjectileTests
    {
        private const string Root = "Assets/_Project/VFX/Projectiles";
        private const string PrefabPath = "Assets/_Project/Prefabs/Combat/Bolt_Rock.prefab";
        private const string SheetPath = Root + "/Textures/T_DustSheet.png";
        private const int Columns = 5, Rows = 5, Cell = 64;

        private static GameObject Prefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, "Bolt_Rock.prefab not found.");
            return prefab;
        }

        private static Transform Child(string name)
        {
            var child = Prefab().transform.Find(name);
            Assert.IsNotNull(child, $"Bolt_Rock has no {name} child.");
            return child;
        }

        private static ParticleSystem Particles(string name)
        {
            var ps = Child(name).GetComponent<ParticleSystem>();
            Assert.IsNotNull(ps, $"{name} has no ParticleSystem.");
            return ps;
        }

        private static Mesh RockMesh(string model) =>
            AssetDatabase.LoadAllAssetsAtPath($"{Root}/Models/{model}.fbx").OfType<Mesh>().First();

        [Test]
        public void Dust_sheet_has_whole_64_pixel_cells_on_the_5_by_5_grid()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath);
            Assert.IsNotNull(texture, "T_DustSheet.png not found.");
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
            Assert.IsFalse(new SerializedObject(bolt).FindProperty("tintWithSpell").boolValue, "the rock keeps its own textures");
        }

        [Test]
        public void Body_is_a_tumbling_rock_picked_from_the_three_variants()
        {
            var body = Child("Body");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_RockBody.mat"),
                body.GetComponent<MeshRenderer>().sharedMaterial);
            Assert.IsNotNull(body.GetComponent<MeshFilter>());
            var tumbling = body.GetComponent<TumblingVariant>();
            Assert.IsNotNull(tumbling, "the body tumbles and picks a variant per launch");
            var variants = new SerializedObject(tumbling).FindProperty("variants");
            var meshes = Enumerable.Range(0, variants.arraySize)
                .Select(i => variants.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
            CollectionAssert.AreEquivalent(new Object[] { RockMesh("Rock_A"), RockMesh("Rock_B"), RockMesh("Rock_C") }, meshes);
        }

        [TestCase("Aura")]
        [TestCase("Trail")]
        public void Dust_plays_the_dust_flipbook(string name)
        {
            var ps = Particles(name);
            var sheet = ps.textureSheetAnimation;
            Assert.IsTrue(sheet.enabled);
            Assert.AreEqual(Columns, sheet.numTilesX);
            Assert.AreEqual(Rows, sheet.numTilesY);
            var material = ps.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            Assert.IsNotNull(material);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath), material.mainTexture);
            Assert.IsFalse(material.IsKeywordEnabled("_SOFTPARTICLES_ON"), "soft particles need the depth texture");
        }

        [Test]
        public void Aura_is_light_brown_dust_around_the_rock()
        {
            var aura = Particles("Aura");
            Assert.AreEqual(ParticleSystemSimulationSpace.Local, aura.main.simulationSpace);
            Assert.IsTrue(aura.main.loop);
            var tint = aura.main.startColor.color;
            Assert.Greater(tint.r, tint.b, "brown: warm, not blue");
            Assert.Greater(tint.g, tint.b, "brown, not red");
            Assert.GreaterOrEqual(tint.r, tint.g);
            Assert.Greater(tint.grayscale, 0.45f, "light brown");
        }

        [Test]
        public void Trail_is_grey_dust_that_falls_off_and_fades()
        {
            var trail = Particles("Trail");
            Assert.AreEqual(ParticleSystemSimulationSpace.World, trail.main.simulationSpace);
            Assert.Greater(trail.emission.rateOverDistance.constant, 0f, "emits along the path, not per second");
            Assert.Greater(trail.main.gravityModifier.constant, 0f, "dust drops like soil");
            var fade = trail.colorOverLifetime;
            Assert.IsTrue(fade.enabled);
            var gradient = fade.color.gradient;
            var start = gradient.Evaluate(0f);
            Assert.Greater(start.a, 0.5f, "strong next to the rock");
            Assert.Less(gradient.Evaluate(1f).a, 0.05f, "gone at the end");
            Assert.Less(Mathf.Abs(start.r - start.g), 0.12f, "grey");
            Assert.Less(Mathf.Abs(start.g - start.b), 0.12f, "grey");
        }

        // Play-test feedback: 0.24 m was too small, 0.51 m too big, 0.38 m close; settled 15 % below that, about
        // 0.32 m across with the Earth spell's size scale applied.
        [Test]
        public void Rocks_are_a_middle_size_that_reads_without_dominating()
        {
            var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>("Assets/_Project/Spells/Spell_Earth.asset");
            var worldDiameter = Child("Body").localScale.x * spell.Projectile.sizeScale;
            Assert.That(worldDiameter, Is.InRange(0.29f, 0.35f));
        }

        // The particle cap must hold the whole dust trail at the Earth spell's launch speed.
        [Test]
        public void Trail_can_hold_the_whole_tail_at_full_speed()
        {
            var trail = Particles("Trail");
            var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>("Assets/_Project/Spells/Spell_Earth.asset");
            var needed = spell.Projectile.speed * trail.emission.rateOverDistance.constant * trail.main.startLifetime.constantMax;
            Assert.GreaterOrEqual(trail.main.maxParticles, Mathf.CeilToInt(needed));
        }

        [Test]
        public void Earth_spell_fires_the_rock_projectile()
        {
            var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>("Assets/_Project/Spells/Spell_Earth.asset");
            Assert.AreEqual(Prefab().GetComponent<Bolt>(), spell.ProjectilePrefab);
        }
    }
}

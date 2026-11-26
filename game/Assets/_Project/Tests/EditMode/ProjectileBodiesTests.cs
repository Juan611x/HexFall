using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // Body layer of the projectile VFX (PSX style): low-poly rock variants and a fireball, both on the PSX Lit
    // shader with low-res textures. The fireball glows through a textured emission, not a flat colour.
    public class ProjectileBodiesTests
    {
        private const string Root = "Assets/_Project/VFX/Projectiles";
        private const string PsxLitPath = "Assets/_Project/Rendering/Shaders/PSXLit.shader";
        private const string RockTexture = "Assets/ThirdParty/AmbientCG/Rock029/Rock029_1K-JPG_Color.jpg";
        private const string FireCoreTexture = Root + "/Textures/T_FireCore.png";

        private static Mesh LoadMesh(string model)
        {
            var mesh = AssetDatabase.LoadAllAssetsAtPath($"{Root}/Models/{model}.fbx").OfType<Mesh>().FirstOrDefault();
            Assert.IsNotNull(mesh, $"{model}.fbx has no mesh.");
            return mesh;
        }

        private static Material LoadMaterial(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/{name}.mat");
            Assert.IsNotNull(material, $"{name}.mat not found.");
            return material;
        }

        [TestCase("Rock_A")]
        [TestCase("Rock_B")]
        [TestCase("Rock_C")]
        [TestCase("Fireball")]
        public void Body_is_low_poly_with_uvs_and_about_unit_diameter(string model)
        {
            var mesh = LoadMesh(model);
            var triangles = mesh.triangles.Length / 3;
            Assert.That(triangles, Is.InRange(20, 120), "low poly");
            Assert.IsNotEmpty(mesh.uv, "textured, so it needs UVs");
            var extents = mesh.bounds.extents;
            foreach (var axis in new[] { extents.x, extents.y, extents.z })
                Assert.That(axis, Is.InRange(0.3f, 0.65f), "about Unity's unit sphere, so the bolt scale keeps meaning");
        }

        [Test]
        public void Rock_variants_have_different_shapes()
        {
            var shapes = new[] { "Rock_A", "Rock_B", "Rock_C" }.Select(m => LoadMesh(m).vertices).ToArray();
            for (var i = 0; i < shapes.Length; i++)
            for (var j = i + 1; j < shapes.Length; j++)
                Assert.IsFalse(shapes[i].SequenceEqual(shapes[j]), $"variant {i} and {j} are identical");
        }

        [Test]
        public void Psx_lit_has_an_emission_map()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(PsxLitPath);
            Assert.IsNotNull(shader);
            Assert.GreaterOrEqual(shader.FindPropertyIndex("_EmissionMap"), 0);
        }

        [Test]
        public void Rock_body_uses_psx_lit_with_the_rock_texture()
        {
            var material = LoadMaterial("M_RockBody");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Shader>(PsxLitPath), material.shader);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Texture2D>(RockTexture), material.GetTexture("_BaseMap"));
        }

        // Play-test feedback: at night the rock read as a dark brown lump. A lighter base tint plus a faint emission
        // through its own texture keep the stone detail readable without making it glow like the fireball.
        [Test]
        public void Rock_body_reads_light_at_night_without_glowing()
        {
            var material = LoadMaterial("M_RockBody");
            Assert.Greater(material.GetColor("_BaseColor").grayscale, 1.05f, "lighter than the raw texture");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Texture2D>(RockTexture), material.GetTexture("_EmissionMap"),
                "the faint emission keeps the stone detail");
            Assert.That(material.GetColor("_EmissionColor").grayscale, Is.InRange(0.15f, 0.45f), "faint, not a glow");
        }

        [Test]
        public void Fire_body_glows_through_the_fire_core_texture()
        {
            var material = LoadMaterial("M_FireBody");
            var core = AssetDatabase.LoadAssetAtPath<Texture2D>(FireCoreTexture);
            Assert.IsNotNull(core, "T_FireCore.png not found.");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Shader>(PsxLitPath), material.shader);
            Assert.AreEqual(core, material.GetTexture("_BaseMap"));
            Assert.AreEqual(core, material.GetTexture("_EmissionMap"));
            var emission = material.GetColor("_EmissionColor");
            Assert.Greater(emission.r + emission.g, 1f, "bright warm glow");
        }

        [Test]
        public void Fire_core_texture_is_low_res_and_point_filtered()
        {
            var importer = AssetImporter.GetAtPath(FireCoreTexture) as TextureImporter;
            Assert.IsNotNull(importer, "T_FireCore.png not found.");
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.IsFalse(importer.mipmapEnabled);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(FireCoreTexture);
            Assert.AreEqual(64, texture.width);
            Assert.AreEqual(64, texture.height);
        }
    }
}

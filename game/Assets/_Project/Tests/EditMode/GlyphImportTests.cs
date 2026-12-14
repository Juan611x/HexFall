using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // Glyph import settings are pinned. The four element runes are glowing art scaled down into the HUD and the kill
    // feed, so they are sampled smoothly with mipmaps; the 16x16 skull is pixel art drawn at 2x and must stay crisp.
    public class GlyphImportTests
    {
        private const string Folder = "Assets/_Project/UI/Hud/Glyphs/";
        private static readonly string[] Runes = { "Air", "Fire", "Earth", "Water" };
        private static readonly string[] PixelGlyphs = { "Skull" };
        private static readonly string[] All = { "Air", "Fire", "Earth", "Water", "Skull" };

        private static TextureImporter ImporterOf(string name) =>
            (TextureImporter)AssetImporter.GetAtPath(Folder + "T_Glyph_" + name + ".png");

        private static Texture2D TextureOf(string name) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "T_Glyph_" + name + ".png");

        [TestCaseSource(nameof(Runes))]
        public void A_rune_is_a_128_by_128_texture(string name)
        {
            var texture = TextureOf(name);
            Assert.IsNotNull(texture, name);
            Assert.AreEqual(128, texture.width);
            Assert.AreEqual(128, texture.height);
        }

        [TestCaseSource(nameof(Runes))]
        public void A_rune_is_sampled_smoothly_with_mipmaps_so_its_glow_survives_the_downscale(string name)
        {
            var importer = ImporterOf(name);
            Assert.AreEqual(FilterMode.Bilinear, importer.filterMode);
            Assert.IsTrue(importer.mipmapEnabled, "mipmaps");
        }

        [Test]
        public void The_old_arcane_pixel_glyph_is_gone()
        {
            Assert.IsNull(TextureOf("Arcane"));
        }

        [TestCaseSource(nameof(PixelGlyphs))]
        public void A_pixel_glyph_is_a_16_by_16_texture(string name)
        {
            var texture = TextureOf(name);
            Assert.IsNotNull(texture, name);
            Assert.AreEqual(16, texture.width);
            Assert.AreEqual(16, texture.height);
        }

        [TestCaseSource(nameof(PixelGlyphs))]
        public void A_pixel_glyph_is_sampled_with_the_point_filter_and_has_no_mipmaps(string name)
        {
            var importer = ImporterOf(name);
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.IsFalse(importer.mipmapEnabled, "mipmaps");
        }

        [TestCaseSource(nameof(All))]
        public void A_glyph_is_uncompressed_clamped_and_keeps_its_size(string name)
        {
            var importer = ImporterOf(name);
            Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression);
            Assert.AreEqual(TextureImporterNPOTScale.None, importer.npotScale);
            Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapMode);
        }

        [TestCaseSource(nameof(All))]
        public void A_glyph_is_srgb_colour_and_its_alpha_is_transparency(string name)
        {
            var importer = ImporterOf(name);
            Assert.IsTrue(importer.sRGBTexture, "sRGB");
            Assert.IsTrue(importer.alphaIsTransparency, "alpha is transparency");
            Assert.AreEqual(TextureImporterAlphaSource.FromInput, importer.alphaSource);
            Assert.AreEqual(TextureImporterType.Default, importer.textureType);
        }
    }
}

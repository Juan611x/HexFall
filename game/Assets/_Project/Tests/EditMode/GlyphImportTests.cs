using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The 16x16 kill-feed glyphs are drawn at 2x: they must stay crisp, so the import settings are pinned.
    public class GlyphImportTests
    {
        private const string Folder = "Assets/_Project/UI/Hud/Glyphs/";
        private static readonly string[] Names = { "Arcane", "Fire", "Earth", "Water", "Skull" };

        private static TextureImporter ImporterOf(string name) =>
            (TextureImporter)AssetImporter.GetAtPath(Folder + "T_Glyph_" + name + ".png");

        [TestCaseSource(nameof(Names))]
        public void A_glyph_is_a_16_by_16_texture(string name)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "T_Glyph_" + name + ".png");
            Assert.IsNotNull(texture, name);
            Assert.AreEqual(16, texture.width);
            Assert.AreEqual(16, texture.height);
        }

        [TestCaseSource(nameof(Names))]
        public void A_glyph_is_sampled_with_the_point_filter_so_it_never_blurs(string name)
        {
            Assert.AreEqual(FilterMode.Point, ImporterOf(name).filterMode);
        }

        [TestCaseSource(nameof(Names))]
        public void A_glyph_has_no_mipmaps_no_compression_and_keeps_its_size(string name)
        {
            var importer = ImporterOf(name);
            Assert.IsFalse(importer.mipmapEnabled, "mipmaps");
            Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression);
            Assert.AreEqual(TextureImporterNPOTScale.None, importer.npotScale);
            Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapMode);
        }

        [TestCaseSource(nameof(Names))]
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

using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The tutorial card's sprites are pixel art drawn by USS at fixed sizes: UI sprites with point filtering, no
    // compression and no mipmaps, so their edges stay crisp.
    public class TutorialCardTextureTests
    {
        private const string Folder = "Assets/_Project/UI/Textures/Tutorial/";

        private static readonly string[] Files =
        {
            "T_Tut_HealthPotion.png", "T_Tut_ShieldRefill.png", "T_Tut_OrbFire.png", "T_Tut_OrbWater.png", "T_Tut_OrbEarth.png",
        };

        [TestCaseSource(nameof(Files))]
        public void Sprites_exist_with_crisp_ui_import_settings(string file)
        {
            var path = Folder + file;
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>(path), file + " is imported");
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.IsNotNull(importer, file + " has an importer");
            Assert.AreEqual(TextureImporterType.Sprite, importer.textureType, file);
            Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode, file + " sprite mode");
            Assert.AreEqual(FilterMode.Point, importer.filterMode, file + " filter");
            Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression, file + " compression");
            Assert.IsFalse(importer.mipmapEnabled, file + " mipmaps");
            Assert.IsTrue(importer.alphaIsTransparency, file + " alphaIsTransparency");
            Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapModeU, file + " wrap U");
            Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapModeV, file + " wrap V");
        }
    }
}

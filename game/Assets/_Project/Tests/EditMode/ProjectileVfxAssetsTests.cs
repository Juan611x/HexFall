using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // Third-party textures of the projectile VFX (body, aura, trail). Originals are kept unmodified next to their
    // license; the PSX look comes from the import settings: point filtering, no mipmaps, and a 64 px cap on the rock.
    public class ProjectileVfxAssetsTests
    {
        private const string FireSheet = "Assets/ThirdParty/Limphands/PS1Fire/Fire Spritesheet.png";
        private const string SmokeSheet = "Assets/ThirdParty/OpenGameArt/SmokeSpriteSheet/smoke_sheet.png";
        private const string RockColor = "Assets/ThirdParty/AmbientCG/Rock029/Rock029_1K-JPG_Color.jpg";

        private static TextureImporter ImporterOf(string path)
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>(path), $"{path} not found.");
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Assert.IsNotNull(importer, $"{path} has no texture importer.");
            return importer;
        }

        [TestCase(FireSheet)]
        [TestCase(SmokeSheet)]
        [TestCase(RockColor)]
        public void Texture_is_point_filtered_without_mipmaps(string path)
        {
            var importer = ImporterOf(path);
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.IsFalse(importer.mipmapEnabled);
        }

        [TestCase(FireSheet)]
        [TestCase(SmokeSheet)]
        [TestCase(RockColor)]
        public void Pack_license_travels_with_the_original(string path)
        {
            var license = Path.Combine(Directory.GetCurrentDirectory(), Path.GetDirectoryName(path), "License.txt");
            Assert.IsTrue(File.Exists(license), license);
        }

        [Test]
        public void Rock_texture_is_capped_at_64_pixels()
        {
            var importer = ImporterOf(RockColor);
            Assert.AreEqual(64, importer.maxTextureSize);
            // Every platform override the importer holds: one turned on later must not lift the cap unnoticed.
            // Names come from the importer's own serialized overrides, so none is a guess it would ignore.
            var overrides = new SerializedObject(importer).FindProperty("m_PlatformSettings");
            for (var i = 0; i < overrides.arraySize; i++)
            {
                var platform = overrides.GetArrayElementAtIndex(i).FindPropertyRelative("m_BuildTarget").stringValue;
                if (platform == "DefaultTexturePlatform") continue;
                var settings = importer.GetPlatformTextureSettings(platform);
                if (settings.overridden) Assert.AreEqual(64, settings.maxTextureSize, platform);
            }
        }

        // A non-power-of-two rescale stretches the sheet unevenly and breaks the flipbook grid; only a uniform
        // downscale (max size) is allowed, so the imported texture keeps the source aspect ratio.
        [TestCase(FireSheet, 3072, 2816)]
        [TestCase(SmokeSheet, 1280, 1280)]
        public void Sprite_sheets_keep_their_grid_aspect(string path, int sourceWidth, int sourceHeight)
        {
            var importer = ImporterOf(path);
            Assert.AreEqual(TextureImporterNPOTScale.None, importer.npotScale);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Assert.AreEqual((float)sourceWidth / sourceHeight, (float)texture.width / texture.height, 0.01f);
            Assert.LessOrEqual(texture.width, 1024, "keep the sheet small for WebGL memory");
        }

        [TestCase(FireSheet)]
        [TestCase(SmokeSheet)]
        public void Sprite_sheets_keep_their_alpha(string path)
        {
            var importer = ImporterOf(path);
            Assert.IsTrue(importer.alphaIsTransparency);
            Assert.AreNotEqual(TextureImporterAlphaSource.None, importer.alphaSource);
        }
    }
}

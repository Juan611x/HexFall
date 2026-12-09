using System.IO;
using HexFall.Player;
using UnityEditor;
using UnityEngine;

namespace HexFall.Editor.Wizard
{
    // Generates the single-channel suit mask from the Quaternius wizard texture: white where the suit is blue.
    public static class WizardSuitMaskGenerator
    {
        public const string SourcePath = "Assets/ThirdParty/Quaternius/Wizard/Textures/Wizard_Texture.png";
        public const string MaskPath = "Assets/_Project/Art/Characters/Wizard/Wizard_SuitMask.png";

        [MenuItem("HexFall/Wizard/Generate Suit Mask")]
        public static void Generate()
        {
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                source.LoadImage(File.ReadAllBytes(SourcePath));
                var pixels = source.GetPixels32();
                var mask = new Color32[pixels.Length];
                for (var i = 0; i < pixels.Length; i++)
                {
                    var m = SuitMaskClassifier.Mask(pixels[i].r, pixels[i].g, pixels[i].b);
                    mask[i] = new Color32(m, m, m, 255);
                }

                var output = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
                try
                {
                    output.SetPixels32(mask);
                    Directory.CreateDirectory(Path.GetDirectoryName(MaskPath));
                    File.WriteAllBytes(MaskPath, output.EncodeToPNG());
                }
                finally
                {
                    Object.DestroyImmediate(output);
                }
            }
            finally
            {
                Object.DestroyImmediate(source);
            }

            AssetDatabase.ImportAsset(MaskPath, ImportAssetOptions.ForceUpdate);
            ConfigureImport();
        }

        // Linear, stored as R8, point filtered and without mipmaps, like the base map.
        private static void ConfigureImport()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(MaskPath);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "DefaultTexturePlatform",
                overridden = true,
                format = TextureImporterFormat.R8,
                maxTextureSize = 2048,
                textureCompression = TextureImporterCompression.Uncompressed,
            });
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = false;
            importer.SaveAndReimport();
        }
    }
}

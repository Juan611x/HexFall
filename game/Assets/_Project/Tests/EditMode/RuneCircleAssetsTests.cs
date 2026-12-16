using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HexFall.UI.Tests
{
    // The rune circle VFX assets live under _Project/VFX/RuneCircles; the tutorial pack is credited under ThirdParty.
    public class RuneCircleAssetsTests
    {
        private const string Root = "Assets/_Project/VFX/RuneCircles";
        private const string PackPath = "Assets/ThirdParty/FlexUnit/MagicSpellCircle";

        private static Material LoadMaterial(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/{name}.mat");
            Assert.IsNotNull(material, $"{name}.mat not found.");
            return material;
        }

        private static Texture TextureOf(Material material, string property)
        {
            Assert.IsTrue(material.HasProperty(property), $"{material.name} has no {property}.");
            return material.GetTexture(property);
        }

        private static Texture LoadTexture(string path)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Assert.IsNotNull(texture, $"{path} not found.");
            return texture;
        }

        [TestCase("M_RuneCircle_Launch")]
        [TestCase("M_RuneCircle_Teleport")]
        public void CircleMaterialsUseTheRuneCircleShader(string materialName)
        {
            var material = LoadMaterial(materialName);
            var graph = AssetDatabase.LoadMainAssetAtPath($"{Root}/Shaders/SG_RuneCircle.shadergraph");
            Assert.IsNotNull(graph, "SG_RuneCircle.shadergraph not found.");
            Assert.IsNotNull(material.shader);
            Assert.AreEqual(AssetDatabase.GetAssetPath(graph), AssetDatabase.GetAssetPath(material.shader));
        }

        // A transparent quad still renders its full square into the shadow map, which shows up as a dark square on the floor.
        [TestCase("RuneCircle")]
        [TestCase("RuneCircle_Teleport")]
        [TestCase("RuneCircle_Launch")]
        [TestCase("RespawnCircle")]
        public void CirclePrefabsNeverCastOrReceiveShadows(string prefabName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/RuneCircles/{prefabName}.prefab");
            Assert.IsNotNull(prefab, $"{prefabName}.prefab not found.");
            foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
            {
                Assert.AreEqual(ShadowCastingMode.Off, renderer.shadowCastingMode, $"{prefabName}/{renderer.name} casts shadows.");
                Assert.IsFalse(renderer.receiveShadows, $"{prefabName}/{renderer.name} receives shadows.");
            }
        }

        [TestCase("M_RuneCircle_Launch")]
        [TestCase("M_RuneCircle_Teleport")]
        [TestCase("M_RuneCircle_Respawn")]
        public void CircleMaterialsHaveNoShadowCasterPass(string materialName)
        {
            Assert.AreEqual(-1, LoadMaterial(materialName).FindPass("ShadowCaster"), $"{materialName} still has a ShadowCaster pass.");
        }

        [Test]
        public void LaunchCircleUsesTheOrangeTexture()
        {
            var expected = LoadTexture($"{PackPath}/T_SpellCircle_Orange.png");
            Assert.AreEqual(expected, TextureOf(LoadMaterial("M_RuneCircle_Launch"), "_MainTextura"));
        }

        [Test]
        public void TeleportCircleUsesTheGeneratedTexture()
        {
            var expected = LoadTexture($"{Root}/Textures/T_RuneCircle_Teleport.png");
            Assert.AreEqual(expected, TextureOf(LoadMaterial("M_RuneCircle_Teleport"), "_MainTextura"));
        }

        [Test]
        public void RespawnCircleUsesTheWhiteGeneratedTextureOnTheRuneShader()
        {
            var material = LoadMaterial("M_RuneCircle_Respawn");
            Assert.AreEqual(LoadTexture($"{Root}/Textures/T_RuneCircle_Respawn.png"), TextureOf(material, "_MainTextura"));
            Assert.AreEqual(LoadMaterial("M_RuneCircle_Teleport").shader, material.shader);
        }

        private const string ZoneMarkerTexture = Root + "/Textures/T_ZoneMarker_Circle.png";

        [Test]
        public void ZoneMarkerTextureImportsLikeTheRespawnOne()
        {
            LoadTexture(ZoneMarkerTexture);
            var zone = (TextureImporter)AssetImporter.GetAtPath(ZoneMarkerTexture);
            var respawn = (TextureImporter)AssetImporter.GetAtPath($"{Root}/Textures/T_RuneCircle_Respawn.png");
            Assert.AreEqual(respawn.textureType, zone.textureType);
            Assert.AreEqual(respawn.wrapMode, zone.wrapMode);
            Assert.AreEqual(respawn.filterMode, zone.filterMode);
            Assert.AreEqual(respawn.sRGBTexture, zone.sRGBTexture);
            Assert.AreEqual(respawn.alphaSource, zone.alphaSource);
            Assert.AreEqual(respawn.mipmapEnabled, zone.mipmapEnabled);
            Assert.AreEqual(respawn.maxTextureSize, zone.maxTextureSize);
            Assert.AreEqual(TextureWrapMode.Clamp, zone.wrapMode);
        }

        [Test]
        public void ZoneMarkerTextureIsBlackAtItsEdges()
        {
            LoadTexture(ZoneMarkerTexture);
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(source.LoadImage(File.ReadAllBytes(Path.Combine(Directory.GetCurrentDirectory(), ZoneMarkerTexture))));
            var pixels = source.GetPixels32();
            int w = source.width, h = source.height, max = 0;
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    if (x >= 4 && x < w - 4 && y >= 4 && y < h - 4) continue;
                    var p = pixels[y * w + x];
                    max = Mathf.Max(max, p.r, p.g, p.b);
                }
            Object.DestroyImmediate(source);
            Assert.AreEqual(512, w);
            Assert.LessOrEqual(max, 2, $"Bright pixel (max channel {max}) within 4px of the border.");
        }

        private const string StarTexturePath = Root + "/Textures/T_ZoneMarker_Star.png";

        [Test]
        public void ZoneMarkerStarTextureIsBlackAtItsEdgesAndBrightAtTheCentre()
        {
            LoadTexture(StarTexturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(StarTexturePath);
            Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapMode);
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(source.LoadImage(File.ReadAllBytes(Path.Combine(Directory.GetCurrentDirectory(), StarTexturePath))));
            var pixels = source.GetPixels32();
            int w = source.width, h = source.height, max = 0;
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                    if (x < 2 || x >= w - 2 || y < 2 || y >= h - 2)
                    {
                        var p = pixels[y * w + x];
                        max = Mathf.Max(max, p.r, p.g, p.b);
                    }
            var centre = pixels[(h / 2) * w + w / 2];
            Object.DestroyImmediate(source);
            Assert.AreEqual(w, h);
            Assert.LessOrEqual(max, 2, "Black border.");
            Assert.GreaterOrEqual(centre.r, 240, "Bright core.");
        }

        [TestCase("M_RuneSparks_Respawn")]
        [TestCase("M_RuneEmbers_Respawn")]
        public void RespawnParticlesAreWhiteNotTinted(string materialName)
        {
            var emission = LoadMaterial(materialName).GetColor("_EmissionColor");
            Assert.Greater(Mathf.Min(emission.r, emission.g, emission.b), 2f, "Bright emission on every channel reads white.");
            Assert.Less(Mathf.Max(emission.r, emission.g, emission.b) - Mathf.Min(emission.r, emission.g, emission.b), 0.6f, "Channels stay close, so no purple tint.");
        }

        [TestCase("M_RuneCircle_Launch")]
        [TestCase("M_RuneCircle_Teleport")]
        public void CirclesShareTheNoiseTexture(string materialName)
        {
            var expected = LoadTexture($"{PackPath}/T_SpellCircle_Noise.png");
            Assert.AreEqual(expected, TextureOf(LoadMaterial(materialName), "_NoiseTexture"));
        }

        [Test]
        public void TeleportCircleKeepsTheLaunchTuning()
        {
            var launch = LoadMaterial("M_RuneCircle_Launch");
            var teleport = LoadMaterial("M_RuneCircle_Teleport");
            foreach (var property in new[] { "_ColorIntensity", "_NoiseSpeed", "_RippleCount", "_RippleStrenght", "_RotationSpeed", "_TwilrSpeed" })
                Assert.AreEqual(launch.GetFloat(property), teleport.GetFloat(property), 1e-5f, property);
        }

        // The shader distorts UVs and the texture clamps, so any bright border pixel smears outward.
        // The third-party orange texture is black on its outermost row/column only; the generated one is black within 4px.
        [TestCase("M_RuneCircle_Launch", 1)]
        [TestCase("M_RuneCircle_Teleport", 4)]
        [TestCase("M_RuneCircle_Respawn", 4)]
        public void CircleTexturesAreBlackAtTheirEdges(string materialName, int border)
        {
            var texture = TextureOf(LoadMaterial(materialName), "_MainTextura");
            var path = AssetDatabase.GetAssetPath(texture);
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(source.LoadImage(File.ReadAllBytes(Path.Combine(Directory.GetCurrentDirectory(), path))), path);
            var pixels = source.GetPixels32();
            int w = source.width, h = source.height, max = 0;
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    if (x >= border && x < w - border && y >= border && y < h - border) continue;
                    var p = pixels[y * w + x];
                    max = Mathf.Max(max, p.r, p.g, p.b);
                }
            Object.DestroyImmediate(source);
            Assert.LessOrEqual(max, 2, $"{path} has a bright pixel (max channel {max}) within {border}px of its border.");
        }

        [TestCase("M_RuneSparks_Launch")]
        [TestCase("M_RuneEmbers_Launch")]
        [TestCase("M_RuneSparks_Teleport")]
        [TestCase("M_RuneEmbers_Teleport")]
        public void ParticleMaterialsExist(string materialName)
        {
            Assert.IsNotNull(LoadMaterial(materialName));
        }

        [TestCase("M_RuneSparks_Teleport", "M_RuneSparks_Launch")]
        [TestCase("M_RuneEmbers_Teleport", "M_RuneEmbers_Launch")]
        public void TeleportParticlesAreBluerThanTheLaunchOnes(string teleportName, string launchName)
        {
            var teleport = LoadMaterial(teleportName).GetColor("_EmissionColor");
            var launch = LoadMaterial(launchName).GetColor("_EmissionColor");
            Assert.Greater(teleport.b, teleport.g, "Purple emission has more blue than green.");
            Assert.Greater(teleport.b, launch.b, "Purple emission is bluer than the orange one.");
        }

        [Test]
        public void NoNonCommercialCircleImagesRemainUnderAssets()
        {
            var offenders = AssetDatabase.GetAllAssetPaths()
                .Where(p => p.StartsWith("Assets/"))
                .Where(p => p.Contains("Circle 2") || p.Contains("Circle 3") || p.Contains("Spell Circle/"))
                .ToArray();
            CollectionAssert.IsEmpty(offenders, string.Join("\n", offenders));
        }

        [Test]
        public void TheTutorialPackCarriesItsLicense()
        {
            Assert.IsTrue(File.Exists(Path.Combine(Directory.GetCurrentDirectory(), PackPath, "LICENSE.txt")));
            Assert.IsNotNull(AssetDatabase.LoadMainAssetAtPath($"{PackPath}/Readme.pdf"));
        }
    }
}

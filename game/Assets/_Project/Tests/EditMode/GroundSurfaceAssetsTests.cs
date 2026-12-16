using System.Linq;
using HexFall.Surfaces;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The scenery grounds: Grass_22 and Dirt_02 textures, their PSX Lit materials, and the surfaces they resolve to.
    public class GroundSurfaceAssetsTests
    {
        private const string SurfacesPath = "Assets/_Project/Surfaces";
        private const string MaterialsPath = "Assets/_Project/Art/Environment";
        private const string GrassTexturePath = "Assets/ThirdParty/ScreamingBrainStudios/TinyTexturePack1/Grass_22-128x128.png";
        private const string DirtTexturePath = "Assets/ThirdParty/ScreamingBrainStudios/TinyTexturePack2/Dirt_02-128x128.png";
        private const string FootstepsPath = "Assets/ThirdParty/OpenGameArt/FantozziFootsteps";
        private const string ImpactPath = "Assets/ThirdParty/Kenney/ImpactSounds";

        private static SurfaceDefinition Surface(string name)
        {
            var surface = AssetDatabase.LoadAssetAtPath<SurfaceDefinition>($"{SurfacesPath}/{name}.asset");
            Assert.IsNotNull(surface, $"{name} not found.");
            return surface;
        }

        private static SurfaceRegistry Registry() =>
            AssetDatabase.LoadAssetAtPath<SurfaceRegistry>($"{SurfacesPath}/SurfaceRegistry.asset");

        private static Texture GroundTexture(string path)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture>(path);
            Assert.IsNotNull(texture, $"{path} not found.");
            return texture;
        }

        [Test]
        public void DirtFootstepsAreTheSixFantozziSandClips_WithTheOtherSurfacesRanges()
        {
            var expected = new[] { "L1", "L2", "L3", "R1", "R2", "R3" }
                .Select(s => AssetDatabase.LoadAssetAtPath<AudioClip>($"{FootstepsPath}/Fantozzi-Sand{s}.ogg"))
                .ToArray();
            Assert.That(expected, Has.All.Not.Null, "Missing Fantozzi sand clips.");
            Assert.IsTrue(Surface("Surface_Dirt").TryGetEffect(SurfaceImpact.Footstep, out var effect));
            CollectionAssert.AreEquivalent(expected, effect.clips);
            Assert.IsTrue(Surface("Surface_Grass").TryGetEffect(SurfaceImpact.Footstep, out var grass));
            Assert.AreEqual(grass.volumeRange, effect.volumeRange);
            Assert.AreEqual(grass.pitchRange, effect.pitchRange);
        }

        [Test]
        public void DirtLandsAndSlidesLikeGrass()
        {
            var grass = Surface("Surface_Grass");
            var dirt = Surface("Surface_Dirt");
            foreach (var impact in new[] { SurfaceImpact.Landing, SurfaceImpact.Slide })
            {
                Assert.IsTrue(dirt.TryGetEffect(impact, out var effect), $"Surface_Dirt has no {impact} effect.");
                Assert.IsTrue(grass.TryGetEffect(impact, out var reference));
                CollectionAssert.AreEquivalent(reference.clips, effect.clips, impact.ToString());
                Assert.AreEqual(reference.volumeRange, effect.volumeRange, impact.ToString());
                Assert.AreEqual(reference.pitchRange, effect.pitchRange, impact.ToString());
            }
            Assert.IsTrue(dirt.TryGetEffect(SurfaceImpact.Landing, out var landing));
            Assert.That(landing.clips.Select(c => AssetDatabase.GetAssetPath(c)),
                Has.All.StartWith($"{ImpactPath}/impactSoft_medium_"));
        }

        [TestCase("M_Ground_Grass", GrassTexturePath)]
        [TestCase("M_Ground_Dirt", DirtTexturePath)]
        public void GroundMaterialsUsePsxLitWithTheirTexture(string material, string texturePath)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsPath}/{material}.mat");
            Assert.IsNotNull(mat, $"{material} not found.");
            Assert.AreEqual("HexFall/PSX Lit", mat.shader.name);
            Assert.AreEqual(GroundTexture(texturePath), mat.GetTexture("_BaseMap"));
        }

        [TestCase(GrassTexturePath, "Surface_Grass")]
        [TestCase(DirtTexturePath, "Surface_Dirt")]
        public void RegistryMapsGroundTexturesToTheirSurfaces(string texturePath, string surface)
        {
            Assert.AreEqual(Surface(surface), Registry().Resolve(GroundTexture(texturePath)));
        }

        [TestCase(GrassTexturePath)]
        [TestCase(DirtTexturePath)]
        public void GroundTexturesArePointFilteredRepeatingWithoutMips(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.IsNotNull(importer, $"{path} not found.");
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.AreEqual(TextureWrapMode.Repeat, importer.wrapMode);
            Assert.IsFalse(importer.mipmapEnabled);
            Assert.AreEqual(128, importer.maxTextureSize);
        }
    }
}

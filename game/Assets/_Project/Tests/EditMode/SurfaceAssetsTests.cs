using HexFall.Player;
using HexFall.Surfaces;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The shipped registry maps the walkable textures to their surfaces and the wizard uses it.
    public class SurfaceAssetsTests
    {
        private const string RegistryPath = "Assets/_Project/Surfaces/SurfaceRegistry.asset";
        private const string StonePath = "Assets/_Project/Surfaces/Surface_Stone.asset";
        private const string BrickPath = "Assets/_Project/Surfaces/Surface_Brick.asset";
        private const string DefaultPath = "Assets/_Project/Surfaces/Surface_Default.asset";
        private const string StoneTexturePath = "Assets/_Project/Art/Environment/Textures/T_StoneTiles.png";
        private const string BrickTexturePath = "Assets/_Project/Art/Environment/Textures/T_CastleBrick.png";
        private const string HayPath = "Assets/_Project/Surfaces/Surface_Hay.asset";
        private const string CarpetPath = "Assets/_Project/Surfaces/Surface_Carpet.asset";
        private const string CastleWallTexturePath = "Assets/ThirdParty/ScreamingBrainStudios/TinyTexturePack1/Bricks_01-128x128.png";
        private const string CastleFloorTexturePath = "Assets/ThirdParty/ScreamingBrainStudios/TinyTexturePack2/Tile_05-128x128.png";
        private const string HayTexturePath = "Assets/ThirdParty/TextureCan/Ground0018/ground_0018_color_1k.jpg";
        private const string WoodPath = "Assets/_Project/Surfaces/Surface_Wood.asset";
        private const string PlanksTexturePath = "Assets/ThirdParty/ScreamingBrainStudios/TinyTexturePack2/Wood_07-128x128.png";
        private const string PrefabPath = "Assets/_Project/Prefabs/Characters/PlayerWizard.prefab";

        private static SurfaceRegistry Registry()
        {
            var registry = AssetDatabase.LoadAssetAtPath<SurfaceRegistry>(RegistryPath);
            Assert.IsNotNull(registry, "SurfaceRegistry asset not found.");
            return registry;
        }

        [Test]
        public void RegistryMapsStoneTilesToStone()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture>(StoneTexturePath);
            Assert.IsNotNull(texture, "T_StoneTiles not found.");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<SurfaceDefinition>(StonePath), Registry().Resolve(texture));
        }

        [Test]
        public void RegistryMapsCastleBrickToBrick()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture>(BrickTexturePath);
            Assert.IsNotNull(texture, "T_CastleBrick not found.");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<SurfaceDefinition>(BrickPath), Registry().Resolve(texture));
        }

        [TestCase(CastleWallTexturePath)]
        [TestCase(CastleFloorTexturePath)]
        public void RegistryMapsTheTutorialCastleTexturesToStone(string texturePath)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture>(texturePath);
            Assert.IsNotNull(texture, $"{texturePath} not found.");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<SurfaceDefinition>(StonePath), Registry().Resolve(texture));
        }

        [Test]
        public void RegistryMapsHayToHay()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture>(HayTexturePath);
            Assert.IsNotNull(texture, "Hay texture not found.");
            var hay = AssetDatabase.LoadAssetAtPath<SurfaceDefinition>(HayPath);
            Assert.IsNotNull(hay, "Surface_Hay not found.");
            Assert.AreEqual(hay, Registry().Resolve(texture));
        }

        [Test]
        public void RegistryMapsThePlanksTextureToWood()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture>(PlanksTexturePath);
            Assert.IsNotNull(texture, "Wood_07 texture not found.");
            var wood = AssetDatabase.LoadAssetAtPath<SurfaceDefinition>(WoodPath);
            Assert.IsNotNull(wood, "Surface_Wood not found.");
            Assert.AreEqual(wood, Registry().Resolve(texture));
        }

        [TestCase(SurfaceImpact.Footstep)]
        [TestCase(SurfaceImpact.Landing)]
        public void HayIsAMuffledCarpetStep(SurfaceImpact impact)
        {
            var hay = AssetDatabase.LoadAssetAtPath<SurfaceDefinition>(HayPath);
            var carpet = AssetDatabase.LoadAssetAtPath<SurfaceDefinition>(CarpetPath);
            Assert.IsNotNull(hay, "Surface_Hay not found.");
            Assert.IsTrue(carpet.TryGetEffect(impact, out var carpetEffect));
            Assert.IsTrue(hay.TryGetEffect(impact, out var hayEffect), $"Surface_Hay has no {impact} effect.");
            CollectionAssert.AreEqual(carpetEffect.clips, hayEffect.clips);
            Assert.Less(hayEffect.volumeRange.y, carpetEffect.volumeRange.y, "Hay must be quieter than carpet.");
            Assert.Less(hayEffect.pitchRange.y, carpetEffect.pitchRange.y, "Hay must sound lower than carpet.");
        }

        [Test]
        public void RegistryFallsBackToTheDefaultSurface()
        {
            var registry = Registry();
            Assert.IsNotNull(registry, "SurfaceRegistry asset not found.");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<SurfaceDefinition>(DefaultPath), registry.DefaultSurface);
            Assert.IsNotNull(registry.DefaultSurface);
        }

        [Test]
        public void WizardSensorUsesTheShippedRegistry()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var sensor = prefab.GetComponent<PlayerSurfaceSensor>();
            Assert.IsNotNull(sensor, "PlayerWizard has no PlayerSurfaceSensor.");
            var registry = new SerializedObject(sensor).FindProperty("registry").objectReferenceValue;
            Assert.AreEqual(Registry(), registry);
        }
    }
}

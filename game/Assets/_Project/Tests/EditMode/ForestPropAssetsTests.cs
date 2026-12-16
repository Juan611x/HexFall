using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The scenery props: one PSX Lit cutout material per foliage texture and one prefab per non-winter model
    // of the Elegant Crow tree pack and nature pack. Trees block the player with a trunk capsule; bushes and grass do not.
    public class ForestPropAssetsTests
    {
        private const string TreePackModels = "Assets/ThirdParty/ElegantCrow/TreePack/models";
        private const string NatureModels = "Assets/ThirdParty/ElegantCrow/RetroNaturePack/models/FBX";
        private const string TreePackTextures = "Assets/ThirdParty/ElegantCrow/TreePack/textures";
        private const string NatureTextures = "Assets/ThirdParty/ElegantCrow/RetroNaturePack/textures";
        private const string ForestPath = "Assets/_Project/Art/Environment/Forest";

        private enum Kind { Tree, Bush, Grass }

        private readonly struct Prop
        {
            public readonly string Model;
            public readonly string PrefabPath;
            public readonly string TexturePath;
            public readonly Kind Kind;

            public Prop(string model, string prefabPath, string texturePath, Kind kind)
            {
                Model = model;
                PrefabPath = prefabPath;
                TexturePath = texturePath;
                Kind = kind;
            }
        }

        private static string NameOf(string path) => System.IO.Path.GetFileNameWithoutExtension(path);

        private static IEnumerable<string> Fbx(string folder) =>
            AssetDatabase.FindAssets("t:Model", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => !p.Contains("_winter"))
                .OrderBy(p => p);

        // bush03 -> bush3_summer, tree01 -> tree01_summer, grass01..09 -> grass_summer, patches share one atlas.
        private static string NatureTexture(string folder, string model)
        {
            if (folder == "trees") return $"{NatureTextures}/trees/{model}_summer.png";
            if (folder == "bushes") return $"{NatureTextures}/bushes/bush{int.Parse(model.Substring(4))}_summer.png";
            if (model.StartsWith("grass_patch")) return $"{NatureTextures}/grass/grass_patch_summer.png";
            if (model == "grass_bush") return $"{NatureTextures}/grass/grass_bush_summer.png";
            return $"{NatureTextures}/grass/grass_summer.png";
        }

        private static List<Prop> AllProps()
        {
            var props = new List<Prop>();
            foreach (var path in Fbx(TreePackModels))
            {
                var model = NameOf(path);
                props.Add(new Prop(model, $"{ForestPath}/Prefabs/TreePack/P_{model}.prefab",
                    $"{TreePackTextures}/{model}.png", model.StartsWith("tree") ? Kind.Tree : Kind.Bush));
            }
            foreach (var folder in new[] { "trees", "bushes", "grass" })
            foreach (var path in Fbx($"{NatureModels}/{folder}"))
            {
                var model = NameOf(path);
                var kind = folder == "trees" ? Kind.Tree : folder == "bushes" ? Kind.Bush : Kind.Grass;
                props.Add(new Prop(model, $"{ForestPath}/Prefabs/NaturePack/P_nature_{model}.prefab",
                    NatureTexture(folder, model), kind));
            }
            return props;
        }

        private static GameObject Load(Prop prop) => AssetDatabase.LoadAssetAtPath<GameObject>(prop.PrefabPath);

        // Checks run over every prefab, so a missing one fails them all instead of passing vacuously.
        private static List<(Prop prop, GameObject prefab)> Prefabs()
        {
            var all = AllProps().Select(p => (p, Load(p))).ToList();
            var missing = all.Count(t => t.Item2 == null);
            Assert.AreEqual(0, missing, missing + " of " + all.Count + " prefabs are missing.");
            return all;
        }

        private static void AssertNone(List<string> offenders, string what)
        {
            Assert.IsEmpty(offenders, what + ": " + string.Join(", ", offenders.Take(12)) + (offenders.Count > 12 ? $" (+{offenders.Count - 12} more)" : ""));
        }

        [Test]
        public void TheExpectedModelsAreFound()
        {
            var props = AllProps();
            Assert.AreEqual(72, props.Count, "36+8 tree pack models, 8 trees + 8 bushes + 12 grass nature models.");
            Assert.AreEqual(44, props.Count(p => p.Kind == Kind.Tree), "trees");
            Assert.IsTrue(AllProps().All(p => AssetDatabase.LoadAssetAtPath<Texture2D>(p.TexturePath) != null), "every expected texture exists");
        }

        [Test]
        public void EveryNonWinterModelHasAPrefab()
        {
            AssertNone(AllProps().Where(p => Load(p) == null).Select(p => p.PrefabPath).ToList(), "missing prefabs");
        }

        [Test]
        public void EveryRendererUsesAPsxLitMaterialWithTheModelsTexture()
        {
            var offenders = new List<string>();
            foreach (var (prop, prefab) in Prefabs())
            {
                var renderers = prefab.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) offenders.Add(prop.Model + " has no renderer");
                var expected = AssetDatabase.LoadAssetAtPath<Texture2D>(prop.TexturePath);
                foreach (var renderer in renderers)
                {
                    var materials = renderer.sharedMaterials;
                    if (materials.Length == 0) offenders.Add(prop.Model + " has an empty material list");
                    foreach (var material in materials)
                    {
                        if (material == null) { offenders.Add(prop.Model + " has a missing material"); continue; }
                        if (material.shader == null || material.shader.name != "HexFall/PSX Lit")
                            offenders.Add($"{prop.Model}: {material.name} is not PSX Lit");
                        else if (!material.HasProperty("_BaseMap") || material.GetTexture("_BaseMap") != expected)
                            offenders.Add($"{prop.Model}: {material.name} does not use {prop.TexturePath}");
                    }
                }
            }
            AssertNone(offenders, "material problems");
        }

        [Test]
        public void MaterialsAreNamedAfterTheirTextureAndNeverDuplicated()
        {
            var offenders = new List<string>();
            var byTexture = new Dictionary<Texture, List<Material>>();
            foreach (var (prop, prefab) in Prefabs())
                foreach (var material in prefab.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null))
                {
                    var texture = material.GetTexture("_BaseMap");
                    if (texture == null) continue;
                    if (material.name != "M_Forest_" + texture.name) offenders.Add($"{prop.Model}: {material.name} should be M_Forest_{texture.name}");
                    if (!AssetDatabase.GetAssetPath(material).StartsWith(ForestPath + "/Materials/")) offenders.Add($"{material.name} is outside Forest/Materials");
                    if (!byTexture.TryGetValue(texture, out var list)) byTexture[texture] = list = new List<Material>();
                    if (!list.Contains(material)) list.Add(material);
                }
            offenders.AddRange(byTexture.Where(kv => kv.Value.Count > 1).Select(kv => "duplicate materials for " + kv.Key.name));
            AssertNone(offenders, "material naming");
        }

        [Test]
        public void FoliageMaterialsClipAlphaAndRenderBothSides()
        {
            var offenders = new List<string>();
            foreach (var (prop, prefab) in Prefabs())
                foreach (var material in prefab.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null))
                    if (!material.HasProperty("_AlphaClip") || material.GetFloat("_AlphaClip") != 1f
                        || !material.IsKeywordEnabled("_ALPHATEST_ON")
                        || material.GetFloat("_Cull") != (float)UnityEngine.Rendering.CullMode.Off)
                        offenders.Add($"{prop.Model}: {material.name}");
            AssertNone(offenders, "materials without cutout + double sided");
        }

        [Test]
        public void EveryTreeHasExactlyOneTrunkCapsule()
        {
            var offenders = new List<string>();
            foreach (var (prop, prefab) in Prefabs().Where(t => t.prop.Kind == Kind.Tree))
            {
                var colliders = prefab.GetComponentsInChildren<Collider>(true);
                var capsule = colliders.OfType<CapsuleCollider>().ToArray();
                if (colliders.Length != 1 || capsule.Length != 1) { offenders.Add($"{prop.Model}: {colliders.Length} colliders"); continue; }
                var bounds = prefab.GetComponentsInChildren<Renderer>(true).Select(r => r.localBounds)
                    .Aggregate((a, b) => { a.Encapsulate(b); return a; });
                if (capsule[0].isTrigger || capsule[0].radius <= 0f || capsule[0].height < capsule[0].radius * 2f)
                    offenders.Add($"{prop.Model}: degenerate capsule");
                else if (capsule[0].radius * 2f > Mathf.Min(bounds.size.x, bounds.size.z))
                    offenders.Add($"{prop.Model}: capsule wider than the tree");
            }
            AssertNone(offenders, "tree colliders");
        }

        [Test]
        public void BushesAndGrassHaveNoColliders()
        {
            var offenders = Prefabs().Where(t => t.prop.Kind != Kind.Tree && t.prefab.GetComponentsInChildren<Collider>(true).Length > 0)
                .Select(t => t.prop.Model).ToList();
            AssertNone(offenders, "props with colliders");
        }

        [Test]
        public void PropsAreStaticAndFoliageCastsShadowsExceptGrass()
        {
            var offenders = new List<string>();
            foreach (var (prop, prefab) in Prefabs())
            {
                if (!GameObjectUtility.GetStaticEditorFlags(prefab).HasFlag(StaticEditorFlags.BatchingStatic)) offenders.Add(prop.Model + " is not static");
                var expected = prop.Kind == Kind.Grass ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
                    if (renderer.shadowCastingMode != expected || !renderer.receiveShadows) offenders.Add(prop.Model + " shadows");
            }
            AssertNone(offenders.Distinct().ToList(), "static/shadow setup");
        }

        [Test]
        public void NoPrefabOrMaterialReferencesAWinterAsset()
        {
            if (!AssetDatabase.IsValidFolder(ForestPath)) Assert.Fail(ForestPath + " does not exist.");
            var assets = AssetDatabase.FindAssets("t:Prefab t:Material", new[] { ForestPath }).Select(AssetDatabase.GUIDToAssetPath);
            var offenders = assets.Where(a => AssetDatabase.GetDependencies(a, true).Any(d => d.Contains("_winter"))).ToList();
            AssertNone(offenders, "winter references");
        }
    }
}

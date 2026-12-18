using System.Linq;
using HexFall.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The suit recolor: the generated mask on M_Wizard, the PSXLit options and the WizardSuit component.
    public class WizardSuitTests
    {
        private const string WizardPrefab = "Assets/_Project/Prefabs/Characters/Wizard.prefab";
        private const string SuitMaterial = "Assets/ThirdParty/Quaternius/Wizard/Materials/M_Wizard.mat";
        private const string StaffMaterial = "Assets/ThirdParty/Quaternius/Wizard/Materials/M_WizardStaff.mat";
        private const string MaskPath = "Assets/_Project/Art/Characters/Wizard/Wizard_SuitMask.png";
        private static readonly int SuitColorId = Shader.PropertyToID("_SuitColor");

        private GameObject _instance;

        [TearDown]
        public void TearDown()
        {
            if (_instance != null) Object.DestroyImmediate(_instance);
        }

        private WizardSuit Spawn()
        {
            _instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(WizardPrefab));
            return _instance.GetComponent<WizardSuit>();
        }

        private static Renderer[] SuitRenderers(GameObject go) => go.GetComponentsInChildren<Renderer>(true)
            .Where(r => r.sharedMaterials.Any(m => m != null && AssetDatabase.GetAssetPath(m) == SuitMaterial))
            .ToArray();

        private static Color PropertyColor(Renderer r)
        {
            var slot = System.Array.FindIndex(r.sharedMaterials, m => m != null && AssetDatabase.GetAssetPath(m) == SuitMaterial);
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block, slot);
            return block.GetColor(SuitColorId);
        }

        private static void AssertColor(Color expected, Color actual)
        {
            Assert.AreEqual(expected.r, actual.r, 0.001f, "red channel");
            Assert.AreEqual(expected.g, actual.g, 0.001f, "green channel");
            Assert.AreEqual(expected.b, actual.b, 0.001f, "blue channel");
        }

        [Test]
        public void TheMaskIsAssignedOnTheWizardMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(SuitMaterial);
            Assert.AreEqual(MaskPath, AssetDatabase.GetAssetPath(material.GetTexture("_SuitMask")));
        }

        [Test]
        public void TheSuitDrawsBothFacesSoItsInsideIsVisible()
        {
            // The robe is a single-sided shell: from below or behind, back-face culling leaves a hole.
            var material = AssetDatabase.LoadAssetAtPath<Material>(SuitMaterial);
            Assert.AreEqual((float)UnityEngine.Rendering.CullMode.Off, material.GetFloat("_Cull"));
        }

        [Test]
        public void OtherMaterialsHaveNoMask()
        {
            var staff = AssetDatabase.LoadAssetAtPath<Material>(StaffMaterial);
            Assert.IsNull(staff.GetTexture("_SuitMask"));
        }

        [Test]
        public void TheCommittedMaskMatchesTheClassifierOnEveryTexel()
        {
            var source = new Texture2D(2, 2);
            var mask = new Texture2D(2, 2);
            try
            {
                source.LoadImage(System.IO.File.ReadAllBytes("Assets/ThirdParty/Quaternius/Wizard/Textures/Wizard_Texture.png"));
                mask.LoadImage(System.IO.File.ReadAllBytes(MaskPath));
                Assert.AreEqual(source.width, mask.width, "mask width differs from the texture");
                Assert.AreEqual(source.height, mask.height, "mask height differs from the texture");
                var s = source.GetPixels32();
                var m = mask.GetPixels32();
                for (var i = 0; i < s.Length; i++)
                    if (SuitMaskClassifier.Mask(s[i].r, s[i].g, s[i].b) != m[i].r)
                        Assert.Fail($"Texel {i} differs: regenerate the mask from the HexFall/Wizard menu.");
            }
            finally
            {
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(mask);
            }
        }

        [Test]
        public void TheMaskIsASinglePointFilteredTextureWithoutMipmaps()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(MaskPath);
            Assert.IsFalse(importer.mipmapEnabled);
            Assert.IsFalse(importer.sRGBTexture);
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.AreEqual(TextureFormat.R8, AssetDatabase.LoadAssetAtPath<Texture2D>(MaskPath).format);
        }

        [Test]
        public void TheWizardPrefabCarriesTheSuitComponentDefaultingToBlue()
        {
            var suit = Spawn();
            Assert.IsNotNull(suit);
            Assert.AreEqual(WizardColor.Blue, suit.Color);
        }

        [Test]
        public void SettingAColorTintsEverySuitRenderer()
        {
            var suit = Spawn();
            suit.Color = WizardColor.Red;
            var renderers = SuitRenderers(_instance);
            Assert.IsNotEmpty(renderers);
            foreach (var r in renderers)
                AssertColor(WizardPalette.SuitColor(WizardColor.Red), PropertyColor(r));
        }

        [Test]
        public void ChangingTheColorAgainReplacesTheTint()
        {
            var suit = Spawn();
            suit.Color = WizardColor.Red;
            suit.Color = WizardColor.Yellow;
            foreach (var r in SuitRenderers(_instance))
                AssertColor(WizardPalette.SuitColor(WizardColor.Yellow), PropertyColor(r));
        }

        [Test]
        public void TheStaffIsNeverTinted()
        {
            var suit = Spawn();
            suit.Color = WizardColor.Purple;
            var staff = _instance.GetComponentsInChildren<Renderer>(true)
                .First(r => r.sharedMaterials.Any(m => m != null && AssetDatabase.GetAssetPath(m) == StaffMaterial));
            var block = new MaterialPropertyBlock();
            staff.GetPropertyBlock(block, 0);
            Assert.IsTrue(block.isEmpty);
        }

        [Test]
        public void TheSharedMaterialIsNotModified()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(SuitMaterial);
            var before = material.GetColor(SuitColorId);
            var suit = Spawn();
            suit.Color = WizardColor.Orange;
            Assert.AreEqual(before, material.GetColor(SuitColorId));
        }

        [Test]
        public void TheDefaultBlueIsTheOriginalSuitColor()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(SuitMaterial);
            var original = material.GetColor(SuitColorId);
            var blue = WizardPalette.SuitColor(WizardColor.Blue);
            Assert.AreEqual(original.r, blue.r, 0.01f);
            Assert.AreEqual(original.g, blue.g, 0.01f);
            Assert.AreEqual(original.b, blue.b, 0.01f);
        }
    }
}

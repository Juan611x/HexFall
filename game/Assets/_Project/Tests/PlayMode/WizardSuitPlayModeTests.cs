#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using HexFall.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace HexFall.Net.Tests
{
    // In play mode the wizard owns private copies of its suit materials instead of using property blocks.
    public class WizardSuitPlayModeTests
    {
        private const string WizardPrefab = "Assets/_Project/Prefabs/Characters/Wizard.prefab";
        private const string SuitMaterial = "Assets/ThirdParty/Quaternius/Wizard/Materials/M_Wizard.mat";
        private const string StaffMaterial = "Assets/ThirdParty/Quaternius/Wizard/Materials/M_WizardStaff.mat";
        private static readonly int SuitColorId = Shader.PropertyToID("_SuitColor");

        private GameObject _a;
        private GameObject _b;

        [TearDown]
        public void TearDown()
        {
            if (_a != null) Object.Destroy(_a);
            if (_b != null) Object.Destroy(_b);
        }

        private static GameObject Prefab() => AssetDatabase.LoadAssetAtPath<GameObject>(WizardPrefab);

        private static GameObject Spawn() => Object.Instantiate(Prefab());

        private static Material[] Materials(GameObject go, string assetPath, bool copiesOfIt)
        {
            return go.GetComponentsInChildren<Renderer>(true)
                .SelectMany(r => r.sharedMaterials)
                .Where(m => m != null)
                .Where(m => copiesOfIt ? AssetDatabase.GetAssetPath(m) == string.Empty && m.name.StartsWith(System.IO.Path.GetFileNameWithoutExtension(assetPath))
                                      : AssetDatabase.GetAssetPath(m) == assetPath)
                .ToArray();
        }

        private static void AssertColor(Color expected, Color actual)
        {
            Assert.AreEqual(expected.r, actual.r, 0.001f, "red channel");
            Assert.AreEqual(expected.g, actual.g, 0.001f, "green channel");
            Assert.AreEqual(expected.b, actual.b, 0.001f, "blue channel");
        }

        [UnityTest]
        public IEnumerator EachWizardGetsPrivateSuitMaterialCopiesTintedWithItsColor()
        {
            _a = Spawn();
            _b = Spawn();
            _a.GetComponent<WizardSuit>().Color = WizardColor.Red;
            _b.GetComponent<WizardSuit>().Color = WizardColor.Yellow;
            yield return null;

            var copiesA = Materials(_a, SuitMaterial, true);
            var copiesB = Materials(_b, SuitMaterial, true);
            Assert.IsNotEmpty(copiesA);
            Assert.IsNotEmpty(copiesB);
            CollectionAssert.IsEmpty(copiesA.Intersect(copiesB), "wizards must not share material copies");
            foreach (var m in copiesA) AssertColor(WizardPalette.SuitColor(WizardColor.Red), m.GetColor(SuitColorId));
            foreach (var m in copiesB) AssertColor(WizardPalette.SuitColor(WizardColor.Yellow), m.GetColor(SuitColorId));
            CollectionAssert.IsEmpty(Materials(_a, SuitMaterial, false), "no renderer keeps the shared suit material");
        }

        [UnityTest]
        public IEnumerator ChangingTheColorReusesTheSameCopies()
        {
            _a = Spawn();
            var suit = _a.GetComponent<WizardSuit>();
            suit.Color = WizardColor.Red;
            var first = Materials(_a, SuitMaterial, true);
            suit.Color = WizardColor.Purple;
            suit.Color = WizardColor.Gray;
            yield return null;

            var after = Materials(_a, SuitMaterial, true);
            CollectionAssert.AreEquivalent(first, after, "copies are created once");
            foreach (var m in after) AssertColor(WizardPalette.SuitColor(WizardColor.Gray), m.GetColor(SuitColorId));
        }

        [UnityTest]
        public IEnumerator TheStaffAndTheSharedSuitMaterialAreLeftUntouched()
        {
            var shared = AssetDatabase.LoadAssetAtPath<Material>(SuitMaterial);
            var before = shared.GetColor(SuitColorId);
            _a = Spawn();
            _a.GetComponent<WizardSuit>().Color = WizardColor.Orange;
            yield return null;

            Assert.AreEqual(before, shared.GetColor(SuitColorId), "shared suit material color");
            var staff = _a.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
                .Where(m => m != null && AssetDatabase.GetAssetPath(m) == StaffMaterial).ToArray();
            Assert.IsNotEmpty(staff, "the staff keeps its shared asset material");
        }

        [UnityTest]
        public IEnumerator TheCopiesAreDestroyedWithTheWizard()
        {
            _a = Spawn();
            _a.GetComponent<WizardSuit>().Color = WizardColor.Purple;
            var copies = Materials(_a, SuitMaterial, true);
            Assert.IsNotEmpty(copies);
            Object.Destroy(_a);
            yield return null;
            yield return null;

            foreach (var m in copies) Assert.IsTrue(m == null, "a suit material copy leaked");
        }

        [UnityTest]
        public IEnumerator ChangingTheColorOfThePrefabAssetNeverGivesItRuntimeMaterials()
        {
            var asset = Prefab();
            var suit = asset.GetComponent<WizardSuit>();
            var before = asset.GetComponentsInChildren<Renderer>(true).Select(r => r.sharedMaterials).ToArray();
            var originalColor = suit.Color;
            try
            {
                suit.Color = WizardColor.Red;
                yield return null;
                foreach (var material in asset.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials))
                    Assert.IsTrue(material == null || AssetDatabase.Contains(material),
                        "the prefab asset got a runtime material: " + (material == null ? "(empty slot)" : material.name));
            }
            finally
            {
                // Restore in case the assertion above caught a leak.
                suit.Color = originalColor;
                var renderers = asset.GetComponentsInChildren<Renderer>(true);
                for (var i = 0; i < renderers.Length; i++) renderers[i].sharedMaterials = before[i];
            }
        }
    }
}
#endif

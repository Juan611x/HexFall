using System.Linq;
using HexFall.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HexFall.UI.Tests
{
    // The Sandbox color lineup: one Wizard per match color, each labelled, plus the key that re-deals the colors.
    public class WizardColorLineupSandboxTests
    {
        private const string SandboxPath = "Assets/_Project/Scenes/Sandbox.unity";
        private const string WizardPrefab = "Assets/_Project/Prefabs/Characters/Wizard.prefab";

        private static void WithSandbox(System.Action<Scene> check)
        {
            var scene = SceneManager.GetSceneByPath(SandboxPath);
            var openedHere = !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(SandboxPath, OpenSceneMode.Additive);
            try { check(scene); }
            finally { if (openedHere) EditorSceneManager.CloseScene(scene, true); }
        }

        private static Transform Lineup(Scene scene) => scene.GetRootGameObjects()
            .FirstOrDefault(r => r.name == "WizardColorLineup")?.transform;

        [Test]
        public void TheLineupHoldsSixWizardPrefabInstancesWithSixDistinctColors()
        {
            WithSandbox(scene =>
            {
                var lineup = Lineup(scene);
                Assert.IsNotNull(lineup);
                var suits = lineup.GetComponentsInChildren<WizardSuit>();
                Assert.AreEqual(6, suits.Length);
                CollectionAssert.AreEquivalent(System.Enum.GetValues(typeof(WizardColor)).Cast<WizardColor>(), suits.Select(s => s.Color));
                foreach (var suit in suits)
                {
                    Assert.IsTrue(PrefabUtility.IsAnyPrefabInstanceRoot(suit.gameObject), suit.name);
                    Assert.AreEqual(WizardPrefab, AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(suit.gameObject)));
                }
            });
        }

        [Test]
        public void EveryWizardHasALabelNamingItsColor()
        {
            WithSandbox(scene =>
            {
                var lineup = Lineup(scene);
                var labels = lineup.GetComponentsInChildren<TextMesh>().Select(t => t.text).ToArray();
                foreach (var color in System.Enum.GetValues(typeof(WizardColor)))
                    CollectionAssert.Contains(labels, color.ToString());
            });
        }

        [Test]
        public void TheWizardsFaceTheSpawnAndStandBeyondTheTrainingDummies()
        {
            WithSandbox(scene =>
            {
                foreach (var suit in Lineup(scene).GetComponentsInChildren<WizardSuit>())
                {
                    Assert.Greater(suit.transform.position.z, 11f, suit.name);
                    var toSpawn = (Vector3.zero - suit.transform.position).normalized;
                    Assert.Greater(Vector3.Dot(suit.transform.forward, toSpawn), 0.8f, suit.name);
                }
            });
        }

        [Test]
        public void TheDemoReassignsSixDistinctColorsEveryTimeAndLeavesTheSceneAsItFound()
        {
            WithSandbox(scene =>
            {
                var demo = Lineup(scene).GetComponent<WizardColorLineupDemo>();
                Assert.IsNotNull(demo);
                var original = demo.Wizards.Select(w => w.Color).ToArray();
                try
                {
                    for (var seed = 0; seed < 25; seed++)
                    {
                        var colors = demo.Reassign(new System.Random(seed));
                        Assert.AreEqual(6, colors.Distinct().Count());
                        CollectionAssert.AreEqual(colors, demo.Wizards.Select(w => w.Color).ToArray());
                    }
                }
                finally
                {
                    for (var i = 0; i < original.Length; i++) demo.Wizards[i].Color = original[i];
                }

                CollectionAssert.AreEqual(original, demo.Wizards.Select(w => w.Color).ToArray());
            });
        }

        [Test]
        public void TheDemoBindsAKeyTheGameplayControlsDoNotUse()
        {
            WithSandbox(scene =>
            {
                var demo = Lineup(scene).GetComponent<WizardColorLineupDemo>();
                var controls = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/_Project/Input/HexFallControls.inputactions");
                var used = controls.SelectMany(a => a.bindings).Select(b => b.path).ToArray();
                CollectionAssert.DoesNotContain(used, demo.ReassignBinding);
            });
        }
    }
}

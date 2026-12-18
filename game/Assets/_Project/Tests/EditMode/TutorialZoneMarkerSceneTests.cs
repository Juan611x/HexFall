using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HexFall.UI.Tests
{
    // The tutorial zone markers are white beacons: each marker object holds one ZoneMarker prefab instance and no old cyan ring/beam.
    public class TutorialZoneMarkerSceneTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Tutorial.unity";
        private const string BeaconPath = "Assets/_Project/Prefabs/RuneCircles/ZoneMarker.prefab";
        private static readonly string[] Markers = { "marker_obstacles", "marker_obstacles_end", "marker_courtyard" };

        private Scene _scene;

        [SetUp]
        public void OpenScene()
        {
            _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        }

        [TearDown]
        public void CloseScene()
        {
            EditorSceneManager.CloseScene(_scene, true);
        }

        private Transform Find(string name)
        {
            var found = _scene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(t => t.name == name);
            Assert.IsNotNull(found, $"{name} not found in the tutorial scene.");
            return found;
        }

        [Test]
        public void EachMarkerHoldsOneZoneMarkerPrefabInstance()
        {
            foreach (var name in Markers)
            {
                var marker = Find(name);
                var beacons = marker.Cast<Transform>()
                    .Where(c => PrefabUtility.GetCorrespondingObjectFromSource(c.gameObject) is { } src
                                && AssetDatabase.GetAssetPath(src) == BeaconPath)
                    .ToList();
                Assert.AreEqual(1, beacons.Count, $"{name} should hold exactly one ZoneMarker instance.");
                Assert.AreEqual(Vector3.zero, new Vector3(beacons[0].localPosition.x, 0f, beacons[0].localPosition.z), $"{name} beacon must sit at the marker origin.");
                Assert.IsTrue(marker.gameObject.activeSelf, $"{name} must stay active.");
            }
        }

        [Test]
        public void MarkersNoLongerUseTheOldCyanMaterials()
        {
            foreach (var name in Markers)
            {
                var marker = Find(name);
                var oldOnes = marker.GetComponentsInChildren<Renderer>(true)
                    .SelectMany(r => r.sharedMaterials)
                    .Where(m => m != null && AssetDatabase.GetAssetPath(m).Contains("TutorialMarker"))
                    .ToList();
                Assert.IsEmpty(oldOnes, $"{name} still uses an old tutorial marker material.");
                Assert.IsNull(marker.Find("Ring"), $"{name} still has the old Ring.");
                Assert.IsNull(marker.Find("Beam"), $"{name} still has the old Beam.");
            }
        }
    }
}

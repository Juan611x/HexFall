using System.Collections.Generic;
using System.Linq;
using HexFall.Player.Locomotion;
using HexFall.Surfaces;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HexFall.UI.Tests
{
    // The tutorial's west wall walk: the two climb obstacles must need a climb (above the jump reach, within the climb
    // reach), and every thin top the player could then grab from the air is covered by an invisible PlayerBlocker guard.
    public class TutorialObstacleSceneTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Tutorial.unity";
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Characters/PlayerWizard.prefab";
        private const float WalkFloor = 6f;
        private const int PlayerBlockerLayer = 9;

        private static float Setting(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
            var motor = prefab.GetComponentInChildren<PlayerMotor>(true);
            var prop = new SerializedObject(motor).FindProperty(path);
            Assert.IsNotNull(prop, $"{path} not serialized.");
            return prop.floatValue;
        }

        private static float StepOffset() => AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab)
            .GetComponentInChildren<CharacterController>(true).stepOffset;

        private static void WithScene(System.Action<Scene> check)
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            var openedHere = !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try { check(scene); }
            finally { if (openedHere) EditorSceneManager.CloseScene(scene, true); }
        }

        private static Transform Find(Scene scene, string name)
        {
            var found = scene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(t => t.name == name);
            Assert.IsNotNull(found, $"{name} not found in the tutorial scene.");
            return found;
        }

        private static Bounds BoundsOf(Scene scene, string name)
        {
            var collider = Find(scene, name).GetComponent<Collider>();
            Assert.IsNotNull(collider, $"{name} has no collider.");
            return collider.bounds;
        }

        private static List<BoxCollider> Guards(Scene scene) =>
            Find(scene, "Wall_Guards").GetComponentsInChildren<BoxCollider>(true)
                .Where(c => c.gameObject.layer == PlayerBlockerLayer).ToList();

        [TestCase("Climb_UpBlock")]
        [TestCase("Climb_OverWall")]
        public void ClimbObstacleNeedsAClimbAndIsWithinItsReach(string name)
        {
            WithScene(scene =>
            {
                var rise = BoundsOf(scene, name).max.y - WalkFloor;
                Assert.Greater(rise, Setting("settings.jumpHeight") + StepOffset(), "Jumpable.");
                Assert.LessOrEqual(rise, Setting("settings.climb.climbMaxHeight"), "Beyond the climb reach.");
            });
        }

        // The player can stand on a 0.5 m deep top from the air at jump peak + climb reach; a guard must rise past that.
        [TestCase("Parapet_South_Outer", true)]
        [TestCase("Parapet_West_Outer", false)]
        [TestCase("Route_Barrier", false)]
        public void ThinTopsOnTheWalkAreGuardedAboveTheAirGrabReach(string name, bool alongX)
        {
            WithScene(scene =>
            {
                var top = BoundsOf(scene, name);
                var reach = WalkFloor + Setting("settings.jumpHeight") + Setting("settings.climb.climbMaxHeight");
                var guards = Guards(scene);
                var length = alongX ? top.size.x : top.size.z;
                var start = alongX ? top.min.x : top.min.z;
                for (var d = 0.01f; d < length + 0.005f; d += 0.5f)
                {
                    var along = start + Mathf.Min(d, length - 0.01f);
                    var point = alongX ? new Vector3(along, top.max.y, top.center.z) : new Vector3(top.center.x, top.max.y, along);
                    Assert.IsTrue(guards.Any(g => Covers(g.bounds, point, reach)),
                        $"{name} is not guarded up to y {reach} at {point}.");
                }
            });
        }

        private static bool Covers(Bounds guard, Vector3 pointOnTop, float reach) =>
            guard.min.x <= pointOnTop.x && pointOnTop.x <= guard.max.x
            && guard.min.z <= pointOnTop.z && pointOnTop.z <= guard.max.z
            && guard.min.y <= pointOnTop.y + 0.001f && guard.max.y >= reach;

        [Test]
        public void GuardsDoNotIntrudeIntoTheWalkLane()
        {
            WithScene(scene =>
            {
                var lane = new Bounds(new Vector3(-17f, (WalkFloor + 8.6f) / 2f, 0f), new Vector3(2.98f, 8.6f - WalkFloor - 0.02f, 36.8f));
                // The crouch gallery roof already fills the lane there; the guard sitting on top of it only
                // stops the player climbing onto the roof, it takes no walkable space.
                var roof = BoundsOf(scene, "Crouch_GalleryRoof");
                foreach (var g in Guards(scene))
                {
                    var b = g.bounds;
                    var onTheRoof = b.min.y >= roof.max.y - 0.001f
                        && b.min.x >= roof.min.x - 0.001f && b.max.x <= roof.max.x + 0.001f
                        && b.min.z >= roof.min.z - 0.001f && b.max.z <= roof.max.z + 0.001f;
                    if (onTheRoof) continue;
                    Assert.IsFalse(b.Intersects(lane), $"{g.name} intrudes into the wall-walk lane.");
                }
            });
        }

        [Test]
        public void TheGalleryRoofIsCappedByAGuardSoItCannotBeClimbed()
        {
            WithScene(scene =>
            {
                var roof = BoundsOf(scene, "Crouch_GalleryRoof");
                var cap = Guards(scene).FirstOrDefault(g =>
                    g.bounds.min.y >= roof.max.y - 0.001f
                    && g.bounds.min.x <= roof.min.x + 0.001f && g.bounds.max.x >= roof.max.x - 0.001f
                    && g.bounds.min.z <= roof.min.z + 0.001f && g.bounds.max.z >= roof.max.z - 0.001f);
                Assert.IsNotNull(cap, "No guard caps the crouch gallery roof.");
                Assert.GreaterOrEqual(cap.bounds.max.y, roof.max.y + 3f, "The cap is too low to stop a climb or an air grab.");
                // The crawl space under the roof stays free of guards.
                foreach (var g in Guards(scene))
                    Assert.IsFalse(g.bounds.Intersects(new Bounds(new Vector3(roof.center.x, (WalkFloor + roof.min.y) / 2f, roof.center.z),
                        new Vector3(roof.size.x - 0.02f, roof.min.y - WalkFloor - 0.02f, roof.size.z - 0.02f))),
                        $"{g.name} blocks the crawl space under the roof.");
            });
        }

        // The flight collides as a smooth ramp through the step nosings (rise 0.25 / run 0.35, first nosing at z -0.39),
        // so a body walking down it follows the slope instead of bouncing off every step.
        [Test]
        public void TheStairFlightCollidesAsARampThroughTheStepNosings()
        {
            WithScene(scene =>
            {
                var flight = Find(scene, "Stairs_ToCourtyard").GetComponent<Collider>();
                var slopeLimit = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponentInChildren<CharacterController>(true).slopeLimit;
                for (var k = 0; k < 24; k++)
                {
                    var z = -0.39f + 0.35f * k + 0.001f;
                    var nosing = 0.25f * (k + 1);
                    var ray = new Ray(new Vector3(-13.5f, 12f, z), Vector3.down);
                    Assert.IsTrue(flight.Raycast(ray, out var hit, 20f), $"No ramp under nosing {k}.");
                    Assert.AreEqual(nosing, hit.point.y, 0.02f, $"Ramp misses nosing {k}.");
                    Assert.LessOrEqual(Vector3.Angle(hit.normal, Vector3.up), slopeLimit, $"Ramp at nosing {k} is not walkable.");
                }
            });
        }

        // The hidden stair colliders carry a plank material so the resolver reads their steps as wood.
        [TestCase("Stairs_ToCourtyard")]
        [TestCase("Stairs_Landing")]
        public void StairStepsSoundLikeWood(string name)
        {
            var registry = AssetDatabase.LoadAssetAtPath<SurfaceRegistry>("Assets/_Project/Surfaces/SurfaceRegistry.asset");
            var wood = AssetDatabase.LoadAssetAtPath<SurfaceDefinition>("Assets/_Project/Surfaces/Surface_Wood.asset");
            Assert.IsNotNull(registry, "SurfaceRegistry not found.");
            Assert.IsNotNull(wood, "Surface_Wood not found.");
            WithScene(scene =>
            {
                var collider = Find(scene, name).GetComponent<Collider>();
                Assert.IsNotNull(collider, $"{name} has no collider.");
                Assert.AreEqual(wood, new MeshSurfaceResolver(registry).Resolve(collider, -1));
            });
        }
    }
}

using HexFall.Net;
using HexFall.World.RuneCircles;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // Where the respawn circle is put and that nothing carries it afterwards.
    public class RespawnCircleSpawnerTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/RuneCircles/RespawnCircle.prefab";
        // A layer no project object uses, and a spot far from the origin, so loaded scene colliders never interfere.
        private const int TestLayer = 20;
        private static readonly Vector3 FarAway = new Vector3(5000f, 10f, 5000f);

        private GameObject _ground;
        private RespawnCircleVfx _circle;

        [TearDown]
        public void TearDown()
        {
            if (_circle != null) Object.DestroyImmediate(_circle.gameObject);
            if (_ground != null) Object.DestroyImmediate(_ground);
        }

        private void AddGround(float topY, int layer)
        {
            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.layer = layer;
            _ground.transform.localScale = new Vector3(20f, 1f, 20f);
            _ground.transform.position = new Vector3(FarAway.x, topY - 0.5f, FarAway.z);
            Physics.SyncTransforms();
        }

        [Test]
        public void The_spot_snaps_down_to_the_ground_on_the_ground_layers()
        {
            AddGround(4f, TestLayer);

            var spot = RespawnCircleSpawner.Ground(FarAway, 1 << TestLayer);

            Assert.AreEqual(4f, spot.y, 1e-3f);
            Assert.AreEqual(FarAway.x, spot.x, 1e-4f);
            Assert.AreEqual(FarAway.z, spot.z, 1e-4f);
        }

        [Test]
        public void The_spot_keeps_its_height_when_no_ground_is_below()
        {
            Assert.AreEqual(FarAway.y, RespawnCircleSpawner.Ground(FarAway, 1 << TestLayer).y, 1e-3f);
        }

        [Test]
        public void The_spot_ignores_layers_outside_the_mask_and_triggers()
        {
            AddGround(4f, 2);
            Assert.AreEqual(FarAway.y, RespawnCircleSpawner.Ground(FarAway, 1 << TestLayer).y, 1e-3f, "other layer");

            _ground.layer = TestLayer;
            _ground.GetComponent<Collider>().isTrigger = true;
            Physics.SyncTransforms();
            Assert.AreEqual(FarAway.y, RespawnCircleSpawner.Ground(FarAway, 1 << TestLayer).y, 1e-3f, "trigger");
        }

        [Test]
        public void The_default_mask_skips_Ignore_Raycast_and_the_player_but_keeps_Default()
        {
            var mask = (int)RespawnCircleSpawner.DefaultGroundLayers;
            Assert.AreEqual(0, mask & (1 << LayerMask.NameToLayer("Ignore Raycast")));
            Assert.AreEqual(0, mask & (1 << LayerMask.NameToLayer("Player")));
            Assert.AreNotEqual(0, mask & 1);
        }

        [Test]
        public void The_circle_is_opened_at_the_spot_in_the_world_and_never_parented()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<RespawnCircleVfx>(PrefabPath);

            _circle = RespawnCircleSpawner.Place(prefab, FarAway);

            Assert.IsNotNull(_circle);
            Assert.IsNull(_circle.transform.parent);
            Assert.AreEqual(0f, (_circle.transform.position - FarAway).magnitude, 1e-4f);
            Assert.AreEqual(RespawnCirclePhase.Growing, _circle.Phase);
        }

        [Test]
        public void The_networked_wizard_prefab_carries_a_spawner_wired_to_the_respawn_circle()
        {
            var wizard = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Characters/PlayerWizard.prefab");

            var spawner = wizard.GetComponent<RespawnCircleSpawner>();

            Assert.IsNotNull(spawner);
            var wired = new SerializedObject(spawner).FindProperty("circlePrefab").objectReferenceValue;
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<RespawnCircleVfx>(PrefabPath), wired);
        }

        [Test]
        public void Nothing_is_placed_without_a_prefab()
        {
            Assert.IsNull(RespawnCircleSpawner.Place(null, FarAway));
        }
    }
}

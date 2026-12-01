using System.Linq;
using HexFall.Net;
using NUnit.Framework;
using Unity.Cinemachine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HexFall.UI.Tests
{
    public class NetworkSandboxSceneTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/NetworkSandbox.unity";
        private const string NetworkedPath = "Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab";

        private static void WithScene(System.Action<Scene> check)
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            var openedHere = !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try { check(scene); }
            finally { if (openedHere) EditorSceneManager.CloseScene(scene, true); }
        }

        private static T Find<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).FirstOrDefault();

        [Test]
        public void The_scene_has_a_network_manager_with_the_networked_player_prefab()
        {
            WithScene(scene =>
            {
                var manager = Find<NetworkManager>(scene);
                Assert.IsNotNull(manager);
                var expected = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkedPath);
                Assert.AreEqual(expected, manager.NetworkConfig.PlayerPrefab);
            });
        }

        [Test]
        public void The_transport_listens_on_websockets_at_localhost_7777()
        {
            WithScene(scene =>
            {
                var manager = Find<NetworkManager>(scene);
                var transport = manager.GetComponent<UnityTransport>();
                Assert.IsNotNull(transport);
                Assert.AreSame(transport, manager.NetworkConfig.NetworkTransport);
                Assert.IsTrue(transport.UseWebSockets);
                Assert.AreEqual("127.0.0.1", transport.ConnectionData.Address);
                Assert.AreEqual(7777, transport.ConnectionData.Port);
            });
        }

        [Test]
        public void The_scene_has_a_dev_bootstrap_a_camera_rig_and_ground()
        {
            WithScene(scene =>
            {
                Assert.IsNotNull(Find<NetworkDevBootstrap>(scene));
                Assert.IsNotNull(Find<Camera>(scene));
                Assert.IsNotNull(Find<CinemachineBrain>(scene));
                Assert.IsNotNull(Find<CinemachineCamera>(scene));
                Assert.IsTrue(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Collider>(true)).Any());
            });
        }

        [Test]
        public void The_scene_holds_no_player_so_that_only_spawned_players_exist()
        {
            WithScene(scene =>
                Assert.IsNull(Find<HexFall.Player.Locomotion.PlayerMotor>(scene)));
        }

        [Test]
        public void The_dev_scene_does_not_take_over_the_build_entry_scene()
        {
            var first = EditorBuildSettings.scenes.FirstOrDefault(s => s.enabled);
            Assert.AreNotEqual(ScenePath, first?.path);
        }
    }
}

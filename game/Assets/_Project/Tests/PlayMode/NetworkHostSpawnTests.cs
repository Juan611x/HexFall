using System.Collections;
using HexFall.Net;
using HexFall.Player;
using HexFall.Player.Locomotion;
using NUnit.Framework;
using Unity.Cinemachine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace HexFall.Net.Tests
{
    // Starts a real host in-process with the networked wizard prefab. A second client in the same process
    // needs NGO's test helpers (a manifest testables entry), so remote copies are covered only by the pure rules.
    public class NetworkHostSpawnTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab";

        private GameObject _managerObject;
        private GameObject _cameraObject;

        [TearDown]
        public void TearDown()
        {
            if (NetworkManager.Singleton != null) NetworkManager.Singleton.Shutdown();
            if (_managerObject != null) Object.DestroyImmediate(_managerObject);
            if (_cameraObject != null) Object.DestroyImmediate(_cameraObject);
        }

        [UnityTest]
        public IEnumerator Host_spawns_an_owned_player_on_slot_zero_that_the_camera_follows()
        {
#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#else
            GameObject prefab = null;
#endif
            Assert.IsNotNull(prefab, "networked wizard prefab missing");

            _cameraObject = new GameObject("TestCamera");
            var camera = _cameraObject.AddComponent<CinemachineCamera>();

            _managerObject = new GameObject("TestNetworkManager");
            var manager = _managerObject.AddComponent<NetworkManager>();
            var transport = _managerObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", TestPorts.For(7791));
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                PlayerPrefab = prefab,
            };

            Assert.IsTrue(manager.StartHost());

            var player = manager.LocalClient?.PlayerObject;
            for (var i = 0; i < 30 && player == null; i++)
            {
                yield return null;
                player = manager.LocalClient?.PlayerObject;
            }
            yield return null;

            Assert.IsNotNull(player, "host player was not spawned");
            Assert.IsTrue(player.IsOwner);
            Assert.IsTrue(player.GetComponent<PlayerInput>().enabled);
            Assert.IsTrue(player.GetComponent<PlayerInputReader>().enabled);
            Assert.IsTrue(player.GetComponent<PlayerLook>().enabled);
            Assert.IsTrue(player.GetComponent<PlayerMotor>().enabled);
            Assert.IsTrue(player.GetComponent<CharacterController>().enabled);
            Assert.AreSame(player.GetComponent<PlayerLook>().CameraTarget, camera.Follow);
            Assert.IsTrue(player.GetComponent<PlayerCombat>().enabled, "owner keeps combat");
            Assert.IsTrue(player.GetComponent<PlayerVitals>().enabled, "owner keeps vitals");
            Assert.IsTrue(player.GetComponent<PlayerIKDriver>().AimsWithLocalCamera);
            Assert.IsNull(player.GetComponent<NetworkLocomotionSync>().Hurtbox, "owner has no hurtbox");

            var motor = player.GetComponent<PlayerMotor>();
            var expected = SpawnLayout.PositionForSlot(0, 8, 4f, new Vector3(0f, 0.1f, 0f));
            var flat = new Vector3(player.transform.position.x - expected.x, 0f, player.transform.position.z - expected.z);
            Assert.Less(flat.magnitude, 0.05f, "player is not on slot 0");
            Assert.IsNotNull(motor);
        }
    }
}

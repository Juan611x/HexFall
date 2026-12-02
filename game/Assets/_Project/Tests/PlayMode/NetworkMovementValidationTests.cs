using System.Collections;
using HexFall.Net;
using HexFall.Player.Locomotion;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.TestTools;

namespace HexFall.Net.Tests
{
    // The server adapter on a real in-process host. The host's own player is skipped by default, so the tests
    // turn host validation on to run the server path (sample, judge, correct the owner) without a second process.
    public class NetworkMovementValidationTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab";

        private GameObject _managerObject;

        [TearDown]
        public void TearDown()
        {
            if (NetworkManager.Singleton != null) NetworkManager.Singleton.Shutdown();
            if (_managerObject != null) Object.DestroyImmediate(_managerObject);
        }

        private IEnumerator StartHost(System.Action<NetworkObject> ready)
        {
#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#else
            GameObject prefab = null;
#endif
            Assert.IsNotNull(prefab, "networked wizard prefab missing");
            _managerObject = new GameObject("TestNetworkManager");
            var manager = _managerObject.AddComponent<NetworkManager>();
            var transport = _managerObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 7792);
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = prefab };
            Assert.IsTrue(manager.StartHost());

            var player = manager.LocalClient?.PlayerObject;
            for (var i = 0; i < 30 && player == null; i++)
            {
                yield return null;
                player = manager.LocalClient?.PlayerObject;
            }
            Assert.IsNotNull(player, "host player was not spawned");
            // Let the spawn placement and the first grounded frames settle.
            for (var i = 0; i < 30; i++) yield return null;
            ready(player);
        }

        [UnityTest]
        public IEnumerator Normal_standing_is_accepted_and_an_injected_jump_is_corrected_back_to_the_owner()
        {
            NetworkObject player = null;
            yield return StartHost(p => player = p);
            var validation = player.GetComponent<NetworkMovementValidation>();
            validation.ValidateHost = true;
            for (var i = 0; i < 30; i++) yield return null;
            Assert.AreEqual(0, validation.Violations, "standing still is not a violation");

            var before = player.transform.position;
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = before + new Vector3(0f, 0f, 40f);
            controller.enabled = true;

            for (var i = 0; i < 90 && validation.Violations == 0; i++) yield return null;
            for (var i = 0; i < 10; i++) yield return null;

            Assert.GreaterOrEqual(validation.Violations, 1, "the jump was not detected");
            var flat = new Vector3(player.transform.position.x - before.x, 0f, player.transform.position.z - before.z);
            Assert.Less(flat.magnitude, 1f, "the owner was not put back where the server last accepted it");
        }

        [UnityTest]
        public IEnumerator A_teleport_the_owner_declares_in_range_is_not_corrected()
        {
            NetworkObject player = null;
            yield return StartHost(p => player = p);
            var validation = player.GetComponent<NetworkMovementValidation>();
            validation.ValidateHost = true;
            for (var i = 0; i < 30; i++) yield return null;

            var motor = player.GetComponent<PlayerMotor>();
            var target = motor.FeetPosition + new Vector3(0f, 0f, 20f);
            Assert.IsTrue(motor.Teleport(target, motor.FacingYaw));
            for (var i = 0; i < 60; i++) yield return null;

            Assert.AreEqual(0, validation.Violations);
            Assert.Less(Mathf.Abs(player.transform.position.z - (target.z)), 1f);
        }
    }
}

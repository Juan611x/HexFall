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
            transport.SetConnectionData("127.0.0.1", TestPorts.For(7792));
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
        public IEnumerator Normal_walking_is_accepted_and_an_injected_jump_is_corrected_back_to_the_owner()
        {
            NetworkObject player = null;
            yield return StartHost(p => player = p);
            var validation = player.GetComponent<NetworkMovementValidation>();
            validation.ValidateHost = true;
            var controller = player.GetComponent<CharacterController>();
            var start = player.transform.position;

            // Walk for a while at a speed the locomotion allows (sprint is 6 m/s): every network tick must pass.
            const float walkSpeed = 4f;
            var walked = 0f;
            var until = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < until)
            {
                var step = walkSpeed * Time.deltaTime;
                controller.Move(Vector3.forward * step);
                walked += step;
                yield return null;
            }
            Assert.Greater(walked, 4f);
            Assert.Greater((player.transform.position - start).magnitude, 4f, "the player did not actually move");
            Assert.AreEqual(0, validation.Violations, "legitimate movement is not a violation");

            var before = player.transform.position;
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
        public IEnumerator A_teleport_between_linked_rune_circles_is_not_corrected()
        {
            NetworkObject player = null;
            yield return StartHost(p => player = p);
            var validation = player.GetComponent<NetworkMovementValidation>();
            validation.ValidateHost = true;
            for (var i = 0; i < 30; i++) yield return null;

            var motor = player.GetComponent<PlayerMotor>();
            var target = motor.FeetPosition + new Vector3(0f, 0f, 20f);
            validation.SetTeleportLinks(new[]
            {
                new TeleportLink(motor.FeetPosition, Quaternion.identity, 1.5f, -1f, 2f, target, 0.5f)
            });
            Assert.IsTrue(motor.Teleport(target, motor.FacingYaw));
            for (var i = 0; i < 60; i++) yield return null;

            Assert.AreEqual(0, validation.Violations);
            Assert.Less(Mathf.Abs(player.transform.position.z - (target.z)), 1f);
        }

        [UnityTest]
        public IEnumerator A_teleport_that_matches_no_rune_circle_is_corrected_back()
        {
            NetworkObject player = null;
            yield return StartHost(p => player = p);
            var validation = player.GetComponent<NetworkMovementValidation>();
            validation.ValidateHost = true;
            validation.SetTeleportLinks(new TeleportLink[0]);
            for (var i = 0; i < 30; i++) yield return null;

            var motor = player.GetComponent<PlayerMotor>();
            var start = player.transform.position;
            Assert.IsTrue(motor.Teleport(motor.FeetPosition + new Vector3(0f, 0f, 20f), motor.FacingYaw));
            for (var i = 0; i < 90 && validation.Violations == 0; i++) yield return null;
            for (var i = 0; i < 10; i++) yield return null;

            Assert.GreaterOrEqual(validation.Violations, 1);
            var flat = new Vector3(player.transform.position.x - start.x, 0f, player.transform.position.z - start.z);
            Assert.Less(flat.magnitude, 1f, "the owner was not sent back");
        }

        [UnityTest]
        public IEnumerator The_servers_slot_placement_accepts_the_owners_own_placement_without_a_violation()
        {
            NetworkObject player = null;
            yield return StartHost(p => player = p);
            var validation = player.GetComponent<NetworkMovementValidation>();
            Assert.IsTrue(validation.IsPlacing, "the server did not open a placement for the assigned slot");

            validation.ValidateHost = true;
            for (var i = 0; i < 60; i++) yield return null;

            Assert.IsFalse(validation.IsPlacing, "the owner's placement was not accepted");
            Assert.AreEqual(0, validation.Violations);
        }

        [UnityTest]
        public IEnumerator A_link_stall_in_the_air_is_not_a_hover_but_a_hover_with_updates_arriving_is()
        {
            NetworkObject player = null;
            yield return StartHost(p => player = p);
            var validation = player.GetComponent<NetworkMovementValidation>();
            var here = player.transform.position;

            Assert.AreEqual(MovementOutcome.Accepted, validation.ProcessSample(here, 100d, LocomotionStateId.Fall));
            // Nothing at all arrives for 4 s: the link stalled, the body did not hover.
            for (var t = 100.5d; t <= 104d; t += 0.5d)
                Assert.AreEqual(MovementOutcome.Accepted, validation.ProcessSample(here, t, LocomotionStateId.Fall, false), "stalled at " + t);
            Assert.AreEqual(0, validation.Violations);

            // Updates keep arriving while the body stays put: that is a hover.
            Assert.AreEqual(MovementOutcome.Accepted, validation.ProcessSample(here, 104.5d, LocomotionStateId.Fall, true));
            Assert.AreEqual(MovementOutcome.Rejected, validation.ProcessSample(here, 106d, LocomotionStateId.Fall, true));
        }

        [UnityTest]
        public IEnumerator A_still_body_in_the_air_is_sampled_and_flagged_as_hovering()
        {
            NetworkObject player = null;
            yield return StartHost(p => player = p);
            var validation = player.GetComponent<NetworkMovementValidation>();
            var here = player.transform.position;

            // Land the placement first, then hang at the same spot claiming to fall: nothing new arrives.
            Assert.AreEqual(MovementOutcome.Accepted, validation.ProcessSample(here, 100d, LocomotionStateId.Fall));
            Assert.AreEqual(MovementOutcome.Accepted, validation.ProcessSample(here, 100.5d, LocomotionStateId.Fall));
            Assert.AreEqual(0, validation.Violations);
            Assert.AreEqual(MovementOutcome.Rejected, validation.ProcessSample(here, 102d, LocomotionStateId.Fall));
            Assert.AreEqual(1, validation.Violations);
        }
    }
}

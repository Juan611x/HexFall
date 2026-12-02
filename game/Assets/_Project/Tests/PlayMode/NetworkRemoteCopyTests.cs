using HexFall.Player.Locomotion;
using NUnit.Framework;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

namespace HexFall.Net.Tests
{
    // Remote-copy behaviour that needs the components' Awake (the motor creates its machine there), which
    // EditMode does not run for an instantiated prefab.
    public class NetworkRemoteCopyTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab";

        private static GameObject Spawn()
        {
#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#else
            GameObject prefab = null;
#endif
            Assert.IsNotNull(prefab, "networked wizard prefab missing");
            return Object.Instantiate(prefab);
        }

        [Test]
        public void A_remote_copy_gets_a_hurtbox_that_follows_the_mirrored_body_height_and_an_owner_has_none()
        {
            var go = Spawn();
            try
            {
                var adapter = go.GetComponent<NetworkPlayerControl>();
                var sync = go.GetComponent<NetworkLocomotionSync>();
                var controller = go.GetComponent<CharacterController>();
                var feetOffset = controller.center.y - controller.height * 0.5f;

                adapter.Apply(PlayerControlRules.Resolve(isSpawned: true, isOwner: false));

                Assert.IsNotNull(sync.Hurtbox);
                Assert.IsTrue(sync.Hurtbox.enabled);
                Assert.IsFalse(sync.Hurtbox.isTrigger);
                Assert.AreEqual(controller.height, sync.Hurtbox.height, 1e-4f, "starts at the standing capsule");

                sync.Receive(NetLocomotion.From(new LocomotionSnapshot(LocomotionStateId.Crouch, 0f, true, 0f, 1.1f, false, false, false)));
                sync.StepHurtbox(10f);

                Assert.AreEqual(1.1f, sync.Hurtbox.height, NetLocomotion.HeightStep);
                Assert.AreEqual(feetOffset + 1.1f * 0.5f, sync.Hurtbox.center.y, 0.02f, "the feet stay put");
                Assert.AreEqual(controller.radius, sync.Hurtbox.radius, 1e-4f);

                adapter.Apply(PlayerControlRules.Resolve(isSpawned: true, isOwner: true));

                Assert.IsTrue(sync.Hurtbox == null || !sync.Hurtbox.enabled);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void A_received_snapshot_drives_the_remote_motors_machine_and_grounding()
        {
            var go = Spawn();
            try
            {
                var motor = go.GetComponent<PlayerMotor>();
                go.GetComponent<NetworkLocomotionSync>().Receive(
                    NetLocomotion.From(new LocomotionSnapshot(LocomotionStateId.Slide, 6f, true, 0f, 1.1f, false, false, false)));

                Assert.AreEqual(LocomotionStateId.Slide, motor.Machine.Current);
                Assert.IsTrue(motor.IsGrounded);
                Assert.AreEqual(6f, motor.Machine.Context.PlanarSpeed, NetLocomotion.SpeedStep);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void A_motor_teleport_is_announced_for_the_network_layer()
        {
            var go = Spawn();
            try
            {
                var motor = go.GetComponent<PlayerMotor>();
                var raised = 0;
                var seen = Vector3.zero;
                var seenYaw = 0f;
                motor.Teleported += (position, rotation) =>
                {
                    raised++;
                    seen = position;
                    seenYaw = rotation.eulerAngles.y;
                };

                Assert.IsTrue(motor.Teleport(new Vector3(5f, 0.1f, -3f), 90f));

                Assert.AreEqual(1, raised);
                Assert.AreEqual(go.transform.position.x, seen.x, 1e-4f);
                Assert.AreEqual(go.transform.position.z, seen.z, 1e-4f);
                Assert.AreEqual(90f, seenYaw, 1e-3f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}

using HexFall.Net;
using HexFall.Player.Locomotion;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HexFall.UI.Tests
{
    public class NetworkPlayerPrefabTests
    {
        private const string BasePath = "Assets/_Project/Prefabs/Characters/PlayerWizard.prefab";
        private const string NetworkedPath = "Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab";

        private static GameObject Networked()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkedPath);
            Assert.IsNotNull(prefab, "PlayerWizard_Networked.prefab not found.");
            return prefab;
        }

        [Test]
        public void The_networked_player_is_a_variant_of_the_base_player()
        {
            var prefab = Networked();
            var source = PrefabUtility.GetCorrespondingObjectFromSource(prefab);

            Assert.AreEqual(PrefabAssetType.Variant, PrefabUtility.GetPrefabAssetType(prefab));
            Assert.AreEqual(BasePath, AssetDatabase.GetAssetPath(source));
        }

        [Test]
        public void The_base_player_stays_free_of_networking()
        {
            var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BasePath);

            Assert.IsNull(basePrefab.GetComponent<NetworkObject>());
            Assert.IsNull(basePrefab.GetComponent<NetworkTransform>());
            Assert.IsNull(basePrefab.GetComponent<NetworkPlayerControl>());
        }

        [Test]
        public void The_networked_player_has_a_network_object_and_the_control_adapter()
        {
            var prefab = Networked();

            Assert.IsNotNull(prefab.GetComponent<NetworkObject>());
            Assert.IsNotNull(prefab.GetComponent<NetworkPlayerControl>());
        }

        [Test]
        public void The_transform_is_owner_authoritative_and_syncs_position_and_yaw_only()
        {
            var transform = Networked().GetComponent<NetworkTransform>();

            Assert.IsNotNull(transform);
            Assert.AreEqual(NetworkTransform.AuthorityModes.Owner, transform.AuthorityMode);
            Assert.IsTrue(transform.SyncPositionX && transform.SyncPositionY && transform.SyncPositionZ);
            Assert.IsTrue(transform.SyncRotAngleY);
            Assert.IsFalse(transform.SyncRotAngleX);
            Assert.IsFalse(transform.SyncRotAngleZ);
            Assert.IsFalse(transform.SyncScaleX || transform.SyncScaleY || transform.SyncScaleZ);
        }

        [Test]
        public void Applying_a_passive_control_switches_off_input_motor_and_controller()
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Networked());
            try
            {
                var adapter = go.GetComponent<NetworkPlayerControl>();
                adapter.Apply(new PlayerControl(false, false, false));

                Assert.IsFalse(go.GetComponent<PlayerInput>().enabled);
                Assert.IsFalse(go.GetComponent<PlayerInputReader>().enabled);
                Assert.IsFalse(go.GetComponent<PlayerLook>().enabled);
                Assert.IsFalse(go.GetComponent<PlayerMotor>().enabled);
                Assert.IsFalse(go.GetComponent<CharacterController>().enabled);

                adapter.Apply(new PlayerControl(true, true, true));

                Assert.IsTrue(go.GetComponent<PlayerInput>().enabled);
                Assert.IsTrue(go.GetComponent<PlayerInputReader>().enabled);
                Assert.IsTrue(go.GetComponent<PlayerLook>().enabled);
                Assert.IsTrue(go.GetComponent<PlayerMotor>().enabled);
                Assert.IsTrue(go.GetComponent<CharacterController>().enabled);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}

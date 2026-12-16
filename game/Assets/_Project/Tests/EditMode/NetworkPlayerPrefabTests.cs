using HexFall.Net;
using HexFall.Player;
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
            Assert.IsNull(basePrefab.GetComponent<NetworkMovementValidation>());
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

        [Test]
        public void Applying_a_look_only_control_keeps_look_and_the_cursor_but_not_the_motor()
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Networked());
            try
            {
                var adapter = go.GetComponent<NetworkPlayerControl>();
                adapter.Apply(PlayerControlRules.Resolve(isSpawned: true, isOwner: true, alive: false));

                Assert.IsTrue(go.GetComponent<PlayerInput>().enabled);
                Assert.IsTrue(go.GetComponent<PlayerInputReader>().enabled);
                Assert.IsTrue(go.GetComponent<PlayerInputReader>().ControlsCursor);
                Assert.IsTrue(go.GetComponent<PlayerLook>().enabled);
                Assert.IsFalse(go.GetComponent<PlayerMotor>().enabled);
                Assert.IsFalse(go.GetComponent<CharacterController>().enabled);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void The_networked_player_validates_its_owners_movement_on_the_server_and_the_base_player_does_not()
        {
            var validation = Networked().GetComponent<NetworkMovementValidation>();

            Assert.IsNotNull(validation);
            Assert.IsFalse(validation.ValidateHost, "the host's own player is not validated by default");
            Assert.IsNull(AssetDatabase.LoadAssetAtPath<GameObject>(BasePath).GetComponent<NetworkMovementValidation>());
        }

        [Test]
        public void The_validation_limits_follow_the_motors_tuning()
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Networked());
            try
            {
                var limits = go.GetComponent<NetworkMovementValidation>().BuildLimits();
                var settings = go.GetComponent<PlayerMotor>().Settings;

                Assert.AreEqual(settings.sprintSpeed, limits.HorizontalSpeed(LocomotionStateId.Grounded), 1e-4f);
                Assert.AreEqual(settings.crouchSpeed, limits.HorizontalSpeed(LocomotionStateId.Crouch), 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static void AssertAll<T>(GameObject go, bool enabled) where T : Behaviour
        {
            var found = go.GetComponentsInChildren<T>(true);
            Assert.IsNotEmpty(found, typeof(T).Name + " is not on the prefab");
            foreach (var behaviour in found) Assert.AreEqual(enabled, behaviour.enabled, typeof(T).Name);
        }

        [Test]
        public void The_networked_player_replicates_its_vitals_and_the_base_player_does_not()
        {
            Assert.IsNotNull(Networked().GetComponent<NetworkVitals>());
            Assert.IsNull(AssetDatabase.LoadAssetAtPath<GameObject>(BasePath).GetComponent<NetworkVitals>());
        }


        [Test]
        public void The_networked_player_keeps_score_and_respawns_and_the_base_player_does_not()
        {
            Assert.IsNotNull(Networked().GetComponent<NetworkScore>());
            Assert.IsNotNull(Networked().GetComponent<NetworkRespawn>());
            Assert.IsNull(AssetDatabase.LoadAssetAtPath<GameObject>(BasePath).GetComponent<NetworkScore>());
            Assert.IsNull(AssetDatabase.LoadAssetAtPath<GameObject>(BasePath).GetComponent<NetworkRespawn>());
        }
        [Test]
        public void The_networked_player_syncs_locomotion_and_the_base_player_does_not()
        {
            Assert.IsNotNull(Networked().GetComponent<NetworkLocomotionSync>());
            Assert.IsNull(AssetDatabase.LoadAssetAtPath<GameObject>(BasePath).GetComponent<NetworkLocomotionSync>());
        }

        [Test]
        public void A_remote_copy_switches_off_combat_hud_and_owner_feedback_and_a_local_one_keeps_them()
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Networked());
            try
            {
                var adapter = go.GetComponent<NetworkPlayerControl>();
                adapter.Apply(PlayerControlRules.Resolve(isSpawned: true, isOwner: false));

                AssertAll<PlayerCombat>(go, false);
                AssertAll<PlayerVitals>(go, false);
                AssertAll<SpellInteractor>(go, false);
                AssertAll<InteractPromptHud>(go, false);
                AssertAll<SpellRingHud>(go, false);
                AssertAll<PortraitColorHud>(go, false);
                // The shield sphere stays on for remote copies: it shows their replicated guard.
                AssertAll<MagicShield>(go, true);
                AssertAll<WizardSfx>(go, false);
                AssertAll<ActionAnimatorBridge>(go, false);
                AssertAll<PlayerFootsteps>(go, false);
                AssertAll<PlayerLandings>(go, false);
                AssertAll<PlayerSlideScrape>(go, false);
                AssertAll<PlayerHurtVoice>(go, false);
                Assert.IsFalse(go.GetComponent<PlayerIKDriver>().AimsWithLocalCamera);
                // The animator and IK keep running: they show the mirrored state.
                AssertAll<PlayerAnimatorBridge>(go, true);
                AssertAll<PlayerIKDriver>(go, true);

                adapter.Apply(PlayerControlRules.Resolve(isSpawned: true, isOwner: true));

                AssertAll<PlayerCombat>(go, true);
                AssertAll<PlayerVitals>(go, true);
                AssertAll<SpellInteractor>(go, true);
                AssertAll<InteractPromptHud>(go, true);
                AssertAll<SpellRingHud>(go, true);
                AssertAll<PortraitColorHud>(go, true);
                AssertAll<MagicShield>(go, true);
                AssertAll<WizardSfx>(go, true);
                AssertAll<ActionAnimatorBridge>(go, true);
                AssertAll<PlayerFootsteps>(go, true);
                AssertAll<PlayerLandings>(go, true);
                AssertAll<PlayerSlideScrape>(go, true);
                AssertAll<PlayerHurtVoice>(go, true);
                Assert.IsTrue(go.GetComponent<PlayerIKDriver>().AimsWithLocalCamera);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}

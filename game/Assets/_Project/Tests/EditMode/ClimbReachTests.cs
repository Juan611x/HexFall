using HexFall.Player.Locomotion;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // A ledge the player cannot jump onto but can climb with a single press: the climb reach on the player
    // prefab must cover the 1.5 m tutorial obstacles while the jump (peak plus step offset) stays below them.
    public class ClimbReachTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Characters/PlayerWizard.prefab";
        private const float ObstacleHeight = 1.5f;

        private static float Setting(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
            Assert.IsNotNull(prefab, "Player prefab not found.");
            var motor = prefab.GetComponentInChildren<PlayerMotor>(true);
            Assert.IsNotNull(motor, "PlayerMotor not found on the prefab.");
            var prop = new SerializedObject(motor).FindProperty(path);
            Assert.IsNotNull(prop, $"{path} not serialized.");
            return prop.floatValue;
        }

        private static float StepOffset()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
            var controller = prefab.GetComponentInChildren<CharacterController>(true);
            Assert.IsNotNull(controller, "CharacterController not found on the prefab.");
            return controller.stepOffset;
        }

        [Test]
        public void ObstacleHeightIsClimbableFromTheGround()
        {
            Assert.GreaterOrEqual(ObstacleHeight, Setting("settings.climb.climbMinHeight"));
            Assert.LessOrEqual(ObstacleHeight, Setting("settings.climb.climbMaxHeight"));
        }

        [Test]
        public void ObstacleHeightIsOutOfTheJumpReach()
        {
            Assert.Less(Setting("settings.jumpHeight") + StepOffset(), ObstacleHeight);
        }

        [Test]
        public void DefaultClimbMaxHeightMatchesThePlayerPrefab()
        {
            Assert.AreEqual(Setting("settings.climb.climbMaxHeight"), new ClimbSettings().climbMaxHeight, 0.0001f);
        }
    }
}

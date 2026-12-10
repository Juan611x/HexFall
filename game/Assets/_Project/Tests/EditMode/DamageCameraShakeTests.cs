using System.Reflection;
using HexFall.Player;
using HexFall.Player.Locomotion;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The player camera feels the local player's damage: a hit that got through makes an impulse, one the shield
    // absorbed completely does not, and the camera prefab carries the pieces that make it felt.
    public class DamageCameraShakeTests
    {
        private const string Prefab = "Assets/_Project/Prefabs/Camera/PlayerFollowCamera.prefab";
        private GameObject _go;
        private DamageCameraShake _shake;

        private void Invoke(string method) =>
            typeof(DamageCameraShake).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_shake, null);

        [SetUp]
        public void SetUp()
        {
            CinemachineImpulseManager.Instance.Clear();
            CinemachineCore.CurrentTimeOverride = 5f;
            _go = new GameObject("Camera");
            _go.AddComponent<CinemachineImpulseSource>();
            _shake = _go.AddComponent<DamageCameraShake>();
            // EditMode does not run the lifecycle messages of a play-mode component.
            Invoke("Awake");
            Invoke("OnEnable");
        }

        [TearDown]
        public void TearDown()
        {
            Invoke("OnDisable");
            Object.DestroyImmediate(_go);
            CinemachineImpulseManager.Instance.Clear();
            CinemachineCore.CurrentTimeOverride = -1f;
        }

        // The camera moves while an impulse is playing: probe a moment after it was made (the bump starts at zero).
        private static bool Felt()
        {
            CinemachineCore.CurrentTimeOverride = 5.1f;
            return CinemachineImpulseManager.Instance.GetImpulseAt(Vector3.zero, false, 1, out var position, out _) && position.sqrMagnitude > 0f;
        }

        [Test]
        public void Damage_that_gets_through_makes_an_impulse()
        {
            LocalDamageFeed.Report(new LocalDamage(30, ParryGrade.None, new Vector3(0f, 0f, 10f), 100));

            Assert.IsTrue(Felt());
        }

        [Test]
        public void A_fully_absorbed_hit_makes_none()
        {
            LocalDamageFeed.Report(new LocalDamage(0, ParryGrade.Perfect, new Vector3(0f, 0f, 10f), 100));

            Assert.IsFalse(Felt());
        }

        [Test]
        public void A_disabled_camera_stops_listening()
        {
            Invoke("OnDisable");

            LocalDamageFeed.Report(new LocalDamage(30, ParryGrade.None, Vector3.forward, 100));

            Assert.IsFalse(Felt());
        }

        [Test]
        public void The_player_camera_prefab_can_shake_and_feel_it()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);

            Assert.IsNotNull(prefab.GetComponent<DamageCameraShake>(), "reacts to the damage signal");
            Assert.IsNotNull(prefab.GetComponent<CinemachineImpulseSource>(), "makes the impulse");
            Assert.IsNotNull(prefab.GetComponent<CinemachineImpulseListener>(), "shakes the camera with it");
        }
    }
}

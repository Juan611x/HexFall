using System.Reflection;
using HexFall.Player.Locomotion;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The mouse sensitivity and invert Y settings. They belong to the mouse: a gamepad stick looks as before.
    public class LookSettingsTests
    {
        private const float Tolerance = 0.00001f;
        private GameObject _player;
        private Transform _target;

        [TearDown]
        public void TearDown()
        {
            GameSettings.Reload();
            if (_player != null) Object.DestroyImmediate(_player);
            if (_target != null) Object.DestroyImmediate(_target.gameObject);
        }

        // Yaw and pitch after one look delta, from a level view facing 90.
        private static (float yaw, float pitch) Look(Vector2 delta, bool isMouse, float sensitivity, bool invertY)
        {
            var (tuned, multiplier) = LookAngles.Tune(delta, isMouse, 0.5f, 3f, sensitivity, invertY);
            return LookAngles.Apply(90f, 0f, tuned, multiplier, -80f, 80f);
        }

        [Test]
        public void TheDefaultsLeaveTheMouseAsBefore()
        {
            var (yaw, pitch) = Look(new Vector2(4f, 6f), true, 1f, false);

            Assert.AreEqual(94f, yaw, Tolerance);
            Assert.AreEqual(-6f, pitch, Tolerance);
        }

        [Test]
        public void SensitivityScalesBothMouseAxes()
        {
            var (yaw, pitch) = Look(new Vector2(4f, 6f), true, 2.5f, false);

            Assert.AreEqual(100f, yaw, Tolerance);
            Assert.AreEqual(-15f, pitch, Tolerance);
        }

        [Test]
        public void InvertYFlipsOnlyTheVerticalMouseAxis()
        {
            var (yaw, pitch) = Look(new Vector2(4f, 6f), true, 1f, true);

            Assert.AreEqual(94f, yaw, Tolerance);
            Assert.AreEqual(6f, pitch, Tolerance);
        }

        [Test]
        public void TheGamepadIgnoresBothMouseSettings()
        {
            var (yaw, pitch) = Look(new Vector2(1f, 1f), false, 2.5f, true);

            Assert.AreEqual(91.5f, yaw, Tolerance);
            Assert.AreEqual(-1.5f, pitch, Tolerance);
        }

        [Test]
        public void ALowSensitivityDoesNotWidenTheDeadZone()
        {
            var (yaw, _) = Look(new Vector2(0.02f, 0f), true, 0.1f, false);

            Assert.AreEqual(90.002f, yaw, 0.0001f);
        }

        [Test]
        public void TheWizardLooksWithTheSharedSettingsAsTheyAreNow()
        {
            var controls = new ControlSettings();
            GameSettings.Replace(null, controls, null);
            _player = new GameObject("Player");
            var look = _player.AddComponent<PlayerLook>();
            _target = new GameObject("CameraTarget").transform;
            typeof(PlayerLook).GetField("cameraTarget", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(look, _target);

            look.Turn(new Vector2(10f, 10f), true, 0.02f);
            controls.SetMouseSensitivity(2f);
            controls.SetInvertY(true);
            look.Turn(new Vector2(10f, 10f), true, 0.02f);

            Assert.AreEqual(30f, look.Yaw, Tolerance);
            Assert.AreEqual(10f, Mathf.DeltaAngle(0f, _target.eulerAngles.x), 0.001f, "10 up, then 20 down");
        }
    }
}

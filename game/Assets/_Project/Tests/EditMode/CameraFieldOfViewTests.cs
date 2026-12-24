using System.Reflection;
using HexFall.Player.Locomotion;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The gameplay camera shows the player's field of view; EditMode runs no lifecycle messages, so the tests
    // send them by reflection.
    public class CameraFieldOfViewTests
    {
        private const string Prefab = "Assets/_Project/Prefabs/Camera/PlayerFollowCamera.prefab";
        private DisplaySettings _display;
        private GameObject _go;
        private CinemachineCamera _camera;
        private CameraFieldOfView _fieldOfView;

        [SetUp]
        public void SetUp()
        {
            _display = new DisplaySettings();
            _display.SetFieldOfView(55);
            GameSettings.Replace(null, null, _display);
            _go = new GameObject("Camera");
            _camera = _go.AddComponent<CinemachineCamera>();
            _camera.Lens.FieldOfView = 40f;
            _fieldOfView = _go.AddComponent<CameraFieldOfView>();
        }

        [TearDown]
        public void TearDown()
        {
            Send("OnDisable");
            Object.DestroyImmediate(_go);
            GameSettings.Reload();
        }

        private void Send(string message) =>
            typeof(CameraFieldOfView).GetMethod(message, BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(_fieldOfView, null);

        [Test]
        public void EnablingAppliesTheSavedFieldOfView()
        {
            Send("OnEnable");

            Assert.AreEqual(55f, _camera.Lens.FieldOfView, 0.0001f);
        }

        [Test]
        public void AChangeReachesTheLensLive()
        {
            Send("OnEnable");

            _display.SetFieldOfView(62);

            Assert.AreEqual(62f, _camera.Lens.FieldOfView, 0.0001f);
        }

        [Test]
        public void ADisabledCameraNoLongerFollows()
        {
            Send("OnEnable");
            Send("OnDisable");

            _display.SetFieldOfView(62);

            Assert.AreEqual(55f, _camera.Lens.FieldOfView, 0.0001f);
        }

        [Test]
        public void TheFollowCameraPrefabCarriesIt()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);

            Assert.IsNotNull(prefab.GetComponent<CameraFieldOfView>());
        }
    }
}

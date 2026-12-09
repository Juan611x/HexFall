using System.Linq;
using HexFall.Player;
using HexFall.World.RuneCircles;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HexFall.UI.Tests
{
    // The Sandbox preview of the respawn circle: a key spawns one in front of the player and it closes by itself.
    public class RespawnCirclePreviewTests
    {
        private const string SandboxPath = "Assets/_Project/Scenes/Sandbox.unity";
        private const string PrefabPath = "Assets/_Project/Prefabs/RuneCircles/RespawnCircle.prefab";

        private GameObject _anchor;
        private GameObject _host;
        private RespawnCircleVfx _spawned;

        [TearDown]
        public void TearDown()
        {
            if (_spawned != null) Object.DestroyImmediate(_spawned.gameObject);
            if (_host != null) Object.DestroyImmediate(_host);
            if (_anchor != null) Object.DestroyImmediate(_anchor);
        }

        private RespawnCirclePreview NewPreview()
        {
            _anchor = new GameObject("Player");
            _anchor.transform.position = new Vector3(2f, 0f, 3f);
            _anchor.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            _host = new GameObject("Preview");
            var preview = _host.AddComponent<RespawnCirclePreview>();
            preview.Configure(AssetDatabase.LoadAssetAtPath<RespawnCircleVfx>(PrefabPath), _anchor.transform, 3f, 2f);
            return preview;
        }

        [Test]
        public void SpawnsAWorldPlacedCircleInFrontOfThePlayerThatClosesByItself()
        {
            var preview = NewPreview();
            _spawned = preview.Spawn();
            Assert.IsNotNull(_spawned);
            Assert.IsNull(_spawned.transform.parent, "The circle is not carried by anything.");
            Assert.AreEqual(5f, _spawned.transform.position.x, 1e-3f);
            Assert.AreEqual(3f, _spawned.transform.position.z, 1e-3f);
            Assert.AreEqual(0f, _spawned.transform.position.y, 1e-3f);
            Assert.AreEqual(2f, _spawned.AutoCloseAfter, 1e-4f);
            Assert.AreEqual(RespawnCirclePhase.Growing, _spawned.Phase);
        }

        [Test]
        public void BindsTheSpawnToAKeyTheControlsDoNotUse()
        {
            Assert.AreEqual("<Keyboard>/g", RespawnCirclePreview.DefaultBinding);
            var controls = System.IO.File.ReadAllText("Assets/_Project/Input/HexFallControls.inputactions");
            StringAssert.DoesNotContain(RespawnCirclePreview.DefaultBinding, controls);
        }

        [Test]
        public void TheSandboxHoldsAPreviewWiredToThePrefabAndThePlayer()
        {
            var scene = SceneManager.GetSceneByPath(SandboxPath);
            var openedHere = !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(SandboxPath, OpenSceneMode.Additive);
            try
            {
                var preview = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RespawnCirclePreview>(true)).FirstOrDefault();
                Assert.IsNotNull(preview, "Sandbox has no RespawnCirclePreview.");
                Assert.AreEqual(PrefabPath, AssetDatabase.GetAssetPath(preview.Prefab));
                Assert.IsNotNull(preview.Anchor);
                Assert.AreEqual("PlayerWizard", preview.Anchor.name);
            }
            finally { if (openedHere) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}

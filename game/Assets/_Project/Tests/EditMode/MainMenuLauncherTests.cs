using System.Linq;
using HexFall.Net;
using HexFall.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HexFall.UI.Tests
{
    public class MainMenuLauncherTests
    {
        private const string MenuPath = "Assets/_Project/Scenes/MainMenu.unity";
        private const string ManagerPrefabPath = "Assets/_Project/Prefabs/Net/NetworkManager.prefab";

        [Test]
        public void The_tutorial_scene_the_menu_opens_is_in_the_build()
        {
            var enabled = EditorBuildSettings.scenes.Where(s => s.enabled)
                .Select(s => System.IO.Path.GetFileNameWithoutExtension(s.path)).ToList();
            CollectionAssert.Contains(enabled, MenuBootstrap.TutorialScene);
        }

        [Test]
        public void The_menu_object_carries_the_network_launcher_with_the_manager_prefab()
        {
            var scene = SceneManager.GetSceneByPath(MenuPath);
            var openedHere = !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(MenuPath, OpenSceneMode.Additive);
            try
            {
                var bootstrap = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MenuBootstrap>(true)).FirstOrDefault();
                Assert.IsNotNull(bootstrap);
                Assert.IsTrue(bootstrap.TryGetComponent<IMatchLauncher>(out var launcher), "MenuBootstrap looks for the launcher on its own object");
                Assert.IsInstanceOf<NetworkMatchLauncher>(launcher);
                var prefab = new SerializedObject((Object)launcher).FindProperty("networkManagerPrefab").objectReferenceValue;
                Assert.AreEqual(AssetDatabase.LoadAssetAtPath<GameObject>(ManagerPrefabPath), prefab);
            }
            finally { if (openedHere) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}

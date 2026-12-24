using System.Linq;
using HexFall.Net;
using HexFall.Tutorial.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace HexFall.UI.Tests
{
    // The options menu as the two playable scenes carry it.
    public class GameOptionsMenuSceneTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/UI/OptionsMenu.prefab";
        private const string UxmlPath = "Assets/_Project/UI/Menu/OptionsMenu.uxml";
        private const string HudSettingsPath = "Assets/_Project/UI/Hud/HudPanelSettings.asset";
        private const string MenuSettingsPath = "Assets/_Project/UI/Themes/HexFallPanelSettings.asset";
        private const string ArenaPath = "Assets/_Project/Scenes/NetworkSandbox.unity";
        private const string TutorialPath = "Assets/_Project/Scenes/Tutorial.unity";

        [Test]
        public void The_prefab_draws_the_shared_menu_over_the_hud()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, PrefabPath);
            Assert.IsNotNull(prefab.GetComponent<GameOptionsMenu>());
            var document = prefab.GetComponent<UIDocument>();
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath), document.visualTreeAsset);

            var settings = document.panelSettings;
            var hud = AssetDatabase.LoadAssetAtPath<PanelSettings>(HudSettingsPath);
            var menu = AssetDatabase.LoadAssetAtPath<PanelSettings>(MenuSettingsPath);
            Assert.IsNotNull(settings);
            Assert.Greater(settings.sortingOrder, hud.sortingOrder);
            Assert.AreSame(menu.themeStyleSheet, settings.themeStyleSheet);
            Assert.AreEqual(menu.scaleMode, settings.scaleMode);
            Assert.AreEqual(menu.referenceResolution, settings.referenceResolution);
            Assert.AreEqual(menu.match, settings.match, "the same size as in the lobby");
        }

        [Test]
        public void The_arena_menu_leaves_the_match() => AssertScene<MatchExit>(ArenaPath, OptionsContext.Match);

        [Test]
        public void The_tutorial_menu_leaves_the_tutorial() =>
            AssertScene<TutorialExit>(TutorialPath, OptionsContext.Tutorial);

        private static void AssertScene<TExit>(string path, OptionsContext context) where TExit : Component, IGameExit
        {
            var scene = SceneManager.GetSceneByPath(path);
            var openedHere = !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var menus = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<GameOptionsMenu>(true)).ToArray();
                Assert.AreEqual(1, menus.Length, "one options menu");
                var menu = menus[0];
                Assert.IsTrue(menu.isActiveAndEnabled);
                Assert.AreEqual(PrefabPath, PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(menu.gameObject));
                Assert.AreEqual((int)context, new SerializedObject(menu).FindProperty("context").enumValueIndex);

                var exits = menu.GetComponents<IGameExit>();
                Assert.AreEqual(1, exits.Length, "one way out");
                Assert.IsInstanceOf<TExit>(exits[0]);
            }
            finally
            {
                if (openedHere) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}

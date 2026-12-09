using System.Linq;
using HexFall.Net;
using NUnit.Framework;
using Unity.Cinemachine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HexFall.UI.Tests
{
    public class NetworkSandboxSceneTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/NetworkSandbox.unity";
        private const string NetworkedPath = "Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab";

        private static void WithScene(System.Action<Scene> check)
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            var openedHere = !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try { check(scene); }
            finally { if (openedHere) EditorSceneManager.CloseScene(scene, true); }
        }

        private static T Find<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).FirstOrDefault();

        private const string ManagerPrefabPath = "Assets/_Project/Prefabs/Net/NetworkManager.prefab";

        // The manager lives in a prefab so the menu can create it before the arena loads; the arena scene only makes
        // one when nobody has (see NetworkManagerSpawner).
        [Test]
        public void The_network_manager_prefab_has_the_networked_player_prefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ManagerPrefabPath);
            Assert.IsNotNull(prefab, ManagerPrefabPath);
            var manager = prefab.GetComponent<NetworkManager>();
            Assert.IsNotNull(manager);
            var expected = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkedPath);
            Assert.AreEqual(expected, manager.NetworkConfig.PlayerPrefab);
            Assert.IsTrue(manager.NetworkConfig.EnableSceneManagement, "the server brings clients into the arena through scene management");
        }

        [Test]
        public void The_manager_transport_listens_on_websockets_at_localhost_7777()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ManagerPrefabPath);
            var manager = prefab.GetComponent<NetworkManager>();
            var transport = prefab.GetComponent<UnityTransport>();
            Assert.IsNotNull(transport);
            Assert.AreSame(transport, manager.NetworkConfig.NetworkTransport);
            Assert.IsTrue(transport.UseWebSockets);
            Assert.AreEqual("127.0.0.1", transport.ConnectionData.Address);
            Assert.AreEqual(7777, transport.ConnectionData.Port);
        }

        [Test]
        public void The_manager_prefab_carries_no_dev_panel_so_a_menu_client_shows_none()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ManagerPrefabPath);
            Assert.IsNull(prefab.GetComponent<NetworkDevBootstrap>());
        }

        [Test]
        public void The_scene_makes_its_manager_from_the_prefab_and_holds_none_itself()
        {
            WithScene(scene =>
            {
                Assert.IsNull(Find<NetworkManager>(scene), "a manager in the scene would duplicate the one a menu client brings along");
                var spawner = Find<NetworkManagerSpawner>(scene);
                Assert.IsNotNull(spawner);
                var assigned = new SerializedObject(spawner).FindProperty("networkManagerPrefab").objectReferenceValue;
                Assert.AreEqual(AssetDatabase.LoadAssetAtPath<GameObject>(ManagerPrefabPath), assigned);
            });
        }

        // The match server does not start in the arena: it waits in an empty scene and loads the arena when the match
        // starts (see MatchCoordinator), so the arena starts no server of its own.
        [Test]
        public void The_arena_does_not_turn_the_process_into_the_match_server()
        {
            WithScene(scene => Assert.IsNull(Find<DedicatedServerBootstrap>(scene), "the server starts in the waiting scene"));
        }

        private const string WaitingScenePath = "Assets/_Project/Scenes/MatchServer.unity";

        private static void WithWaitingScene(System.Action<Scene> check)
        {
            var scene = SceneManager.GetSceneByPath(WaitingScenePath);
            var openedHere = !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(WaitingScenePath, OpenSceneMode.Additive);
            try { check(scene); }
            finally { if (openedHere) EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void The_waiting_scene_can_turn_the_process_into_the_match_server()
        {
            WithWaitingScene(scene =>
            {
                Assert.IsNotNull(Find<DedicatedServerBootstrap>(scene), "without it a server build would sit idle");
                var spawner = Find<NetworkManagerSpawner>(scene);
                Assert.IsNotNull(spawner, "the server needs its network manager");
                var assigned = new SerializedObject(spawner).FindProperty("networkManagerPrefab").objectReferenceValue;
                Assert.AreEqual(AssetDatabase.LoadAssetAtPath<GameObject>(ManagerPrefabPath), assigned);
                Assert.IsNull(Find<NetworkManager>(scene), "the manager comes from the prefab, as in the arena");
            });
        }

        [Test]
        public void The_waiting_scene_holds_nothing_to_see_or_to_spawn()
        {
            WithWaitingScene(scene =>
            {
                Assert.IsNull(Find<NetworkObject>(scene), "nothing networked: a connecting client has nothing to load from it");
                Assert.IsNull(Find<Camera>(scene));
                Assert.IsNull(Find<UnityEngine.UIElements.UIDocument>(scene));
                Assert.IsNull(Find<NetworkDevBootstrap>(scene), "the dev panel is for the arena opened alone");
            });
        }

        [Test]
        public void The_build_lists_the_menu_the_arena_and_the_waiting_scene()
        {
            var enabled = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToList();
            CollectionAssert.Contains(enabled, "Assets/_Project/Scenes/MainMenu.unity");
            CollectionAssert.Contains(enabled, ScenePath);
            CollectionAssert.Contains(enabled, WaitingScenePath, "Netcode loads scenes by name from the build");
            Assert.AreEqual("MainMenu", System.IO.Path.GetFileNameWithoutExtension(enabled[0]), "players start in the menu");
        }

        [Test]
        public void The_scene_names_the_server_uses_match_the_scene_files()
        {
            Assert.AreEqual(MatchScenes.Arena, System.IO.Path.GetFileNameWithoutExtension(ScenePath));
            Assert.AreEqual(MatchScenes.Waiting, System.IO.Path.GetFileNameWithoutExtension(WaitingScenePath));
        }

        [Test]
        public void The_scene_has_a_dev_bootstrap_a_camera_rig_and_ground()
        {
            WithScene(scene =>
            {
                Assert.IsNotNull(Find<NetworkDevBootstrap>(scene));
                Assert.IsNotNull(Find<Camera>(scene));
                Assert.IsNotNull(Find<CinemachineBrain>(scene));
                Assert.IsNotNull(Find<CinemachineCamera>(scene));
                Assert.IsTrue(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Collider>(true)).Any());
            });
        }

        [Test]
        public void The_scene_holds_no_player_so_that_only_spawned_players_exist()
        {
            WithScene(scene =>
                Assert.IsNull(Find<HexFall.Player.Locomotion.PlayerMotor>(scene)));
        }

        private static System.Collections.Generic.List<T> FindAll<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToList();

        [Test]
        public void The_scene_has_the_pickup_hub_with_the_spell_registry_for_the_server()
        {
            WithScene(scene =>
            {
                var hub = Find<NetworkPickups>(scene);
                Assert.IsNotNull(hub, "pickups need the scene-level hub");
                Assert.IsNotNull(hub.GetComponent<NetworkObject>());
                var registry = new SerializedObject(hub).FindProperty("registryAsset").objectReferenceValue;
                Assert.IsNotNull(registry);
            });
        }

        [Test]
        public void The_scene_has_the_match_hub_that_holds_the_match_in_a_waiting_room()
        {
            WithScene(scene =>
            {
                var state = Find<NetworkMatchState>(scene);
                Assert.IsNotNull(state, "without the hub a joining player spawns straight into a running fight");
                Assert.IsNotNull(state.GetComponent<NetworkObject>());
                Assert.AreEqual(MatchPhaseRules.DefaultMinimumPlayers, new SerializedObject(state).FindProperty("minimumPlayers").intValue);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Net/MatchHub.prefab");
                Assert.AreEqual(prefab, PrefabUtility.GetCorrespondingObjectFromSource(state.gameObject));
            });
        }

        [Test]
        public void The_scene_offers_a_spell_of_each_kind_and_something_to_heal_with()
        {
            WithScene(scene =>
            {
                var spells = FindAll<HexFall.Player.SpellPickup>(scene).Select(p => p.Spell).Where(s => s != null).Distinct().ToList();
                Assert.GreaterOrEqual(spells.Count, 3, "fire, earth and water to try");
                Assert.IsTrue(FindAll<HexFall.Player.HealthPotionPickup>(scene).Any(), "a potion to heal with");
                var total = FindAll<HexFall.Player.SpellPickup>(scene).Count + FindAll<HexFall.Player.Pickup>(scene).Count;
                Assert.LessOrEqual(total, HexFall.Player.Server.ServerPickups.MaxPickups);
            });
        }


        // The server turns a spell pickup into a SpellId through the hub's registry; one that is not listed there
        // would silently give nothing (the hub warns at runtime, this catches it in the editor).
        [Test]
        public void Every_spell_pickup_in_the_scene_resolves_in_the_hubs_registry()
        {
            WithScene(scene =>
            {
                var hub = Find<NetworkPickups>(scene);
                var asset = new SerializedObject(hub).FindProperty("registryAsset").objectReferenceValue as HexFall.Player.Server.SpellRegistryAsset;
                Assert.IsNotNull(asset, "the hub has a registry");
                var registry = asset.Build();
                var pickups = FindAll<HexFall.Player.SpellPickup>(scene);
                Assert.IsNotEmpty(pickups);
                foreach (var pickup in pickups)
                {
                    Assert.IsNotNull(pickup.Spell, pickup.name + " offers no spell");
                    Assert.IsTrue(registry.IdOf(pickup.Spell).IsValid, $"{pickup.name} offers {pickup.Spell.name}, which is not in the registry");
                }
            });
        }
        private const string HudPrefabPath = "Assets/_Project/Prefabs/UI/Hud.prefab";

        [Test]
        public void The_scene_has_the_player_hud_with_its_damage_popup_layer()
        {
            WithScene(scene =>
            {
                var hud = Find<HexFall.UI.PlayerHud>(scene);
                Assert.IsNotNull(hud, "without a PlayerHud nothing shows the owner's health, spell ring or prompt");
                Assert.IsNotNull(hud.GetComponent<HexFall.UI.DamagePopupLayer>(), "damage numbers need their layer");
                Assert.IsNotNull(hud.GetComponent<UnityEngine.UIElements.UIDocument>().panelSettings);
                Assert.IsNotNull(hud.GetComponent<UnityEngine.UIElements.UIDocument>().visualTreeAsset);
            });
        }

        [Test]
        public void The_hud_is_the_same_prefab_in_the_network_sandbox_the_sandbox_and_the_map_template()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            Assert.IsNotNull(prefab, "Prefabs/UI/Hud.prefab");
            foreach (var path in new[] { ScenePath, "Assets/_Project/Scenes/Sandbox.unity", "Assets/_Project/Scenes/Templates/MapTemplate.unity" })
            {
                var scene = SceneManager.GetSceneByPath(path);
                var openedHere = !scene.isLoaded;
                if (openedHere) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    var hud = Find<HexFall.UI.PlayerHud>(scene);
                    Assert.IsNotNull(hud, path + " has no PlayerHud");
                    Assert.AreEqual(prefab, PrefabUtility.GetCorrespondingObjectFromSource(hud.gameObject), path + " must use the shared Hud prefab so the scenes cannot drift");
                    Assert.IsNotNull(hud.GetComponent<HexFall.UI.DamagePopupLayer>(), path);
                }
                finally { if (openedHere) EditorSceneManager.CloseScene(scene, true); }
            }
        }

        [Test]
        public void The_networked_wizard_can_show_a_hit_on_itself()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkedPath);
            Assert.IsNotNull(prefab.GetComponent<HexFall.Player.HitShell>());
            Assert.IsNotNull(prefab.GetComponent<HexFall.Player.HitFeedback>());
        }

        [Test]
        public void The_dev_scene_does_not_take_over_the_build_entry_scene()
        {
            var first = EditorBuildSettings.scenes.FirstOrDefault(s => s.enabled);
            Assert.AreNotEqual(ScenePath, first?.path);
        }
    }
}

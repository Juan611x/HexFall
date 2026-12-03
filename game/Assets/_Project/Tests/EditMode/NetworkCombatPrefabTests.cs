using HexFall.Net;
using HexFall.Player;
using HexFall.Player.Server;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The networked wizard carries the cast pipeline wired to the project's spell registry.
    public class NetworkCombatPrefabTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab";
        private const string OfflinePrefabPath = "Assets/_Project/Prefabs/Characters/PlayerWizard.prefab";

        [Test]
        public void The_networked_wizard_has_network_combat_wired_to_the_spell_registry_asset()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var combat = prefab.GetComponent<NetworkCombat>();

            Assert.IsNotNull(combat);
            Assert.IsNotNull(prefab.GetComponent<PlayerCombat>());
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<SpellRegistryAsset>("Assets/_Project/Spells/SpellRegistry.asset"), combat.RegistryAsset);
        }

        [Test]
        public void The_offline_wizard_is_untouched()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OfflinePrefabPath);
            Assert.IsNull(prefab.GetComponent<NetworkCombat>());
        }
    }
}

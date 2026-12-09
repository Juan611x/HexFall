using HexFall.Net;
using HexFall.Player;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The wizard color is on the player prefabs: the suit component on the offline player (so the networked variant
    // inherits it) and the replicated color on the networked one only.
    public class NetworkWizardColorPrefabTests
    {
        private const string BasePath = "Assets/_Project/Prefabs/Characters/PlayerWizard.prefab";
        private const string NetworkedPath = "Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab";

        [Test]
        public void TheOfflinePlayerWearsASuitDefaultingToBlue()
        {
            var suit = AssetDatabase.LoadAssetAtPath<GameObject>(BasePath).GetComponent<WizardSuit>();
            Assert.IsNotNull(suit);
            Assert.AreEqual(WizardColor.Blue, suit.Color);
        }

        [Test]
        public void TheNetworkedPlayerInheritsTheSuitAndCarriesTheReplicatedColor()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkedPath);
            Assert.IsNotNull(prefab.GetComponent<WizardSuit>(), "inherited from the base player");
            Assert.IsNotNull(prefab.GetComponent<NetworkWizardColor>());
            Assert.IsNotNull(prefab.GetComponent<NetworkObject>());
        }

        [Test]
        public void TheOfflinePlayerHasNoNetworkedColor()
        {
            Assert.IsNull(AssetDatabase.LoadAssetAtPath<GameObject>(BasePath).GetComponent<NetworkWizardColor>());
        }
    }
}

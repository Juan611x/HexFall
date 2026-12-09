using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HexFall.Net;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // NetworkManager.prefab enables connection approval, which makes the callback mandatory: a manager without it
    // would never approve a client. The prefab itself carries the installer, so every way of instantiating it
    // (NetworkManagerProvider, a scene instance, a test) gets the seat rule.
    public class MatchApprovalInstallTests
    {
        private const string ManagerPrefabPath = "Assets/_Project/Prefabs/Net/NetworkManager.prefab";
        private const string NetworkManagerScriptGuid = "593a2fe42fa9d37498c96f9a383b6521";

        [Test]
        public void TheManagerPrefabCarriesTheApprovalInstaller()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ManagerPrefabPath);
            Assert.IsNotNull(prefab.GetComponent<MatchApprovalInstaller>());
        }

        [Test]
        public void EveryPrefabWithAnApprovingNetworkManagerCarriesTheInstaller()
        {
            var offenders = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>)
                .Where(p => p != null)
                .Where(p => p.GetComponentsInChildren<NetworkManager>(true)
                    .Any(m => m.NetworkConfig.ConnectionApproval && m.GetComponent<MatchApprovalInstaller>() == null))
                .Select(AssetDatabase.GetAssetPath)
                .ToArray();
            Assert.IsEmpty(offenders, "approving manager without the seat rule: " + string.Join(", ", offenders));
        }

        [Test]
        public void NoSceneHoldsABareNetworkManager()
        {
            // Scenes get their manager from the prefab; a hand-placed one would skip the installer.
            var root = Path.GetFullPath(Path.Combine(Application.dataPath, "_Project"));
            var offenders = Directory.GetFiles(root, "*.unity", SearchOption.AllDirectories)
                .Where(f => File.ReadAllText(f).Contains("guid: " + NetworkManagerScriptGuid))
                .ToArray();
            Assert.IsEmpty(offenders, "scene with its own NetworkManager: " + string.Join(", ", offenders));
        }

        [Test]
        public void TheProviderAddsNoSecondInstall()
        {
            var source = File.ReadAllText("Assets/_Project/Scripts/Net/NetworkManagerProvider.cs");
            Assert.IsFalse(Regex.IsMatch(source, @"MatchApproval\.Install"), "the installer on the prefab is the single install path");
        }
    }
}

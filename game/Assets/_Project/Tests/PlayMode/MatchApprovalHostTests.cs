using System.Collections;
using HexFall.Net;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.TestTools;

namespace HexFall.Net.Tests
{
    // The seat limit against a real in-process host made from the shipped manager prefab. A second client cannot join
    // an in-process host (see NetworkMatchLauncherTests), so the approval callback Netcode would call for a joining
    // client is invoked directly, once with the real occupancy and once with an occupancy of six.
    public class MatchApprovalHostTests
    {
        private const string ManagerPrefabPath = "Assets/_Project/Prefabs/Net/NetworkManager.prefab";

        private NetworkManager _manager;

        [TearDown]
        public void TearDown()
        {
            if (_manager == null) return;
            _manager.Shutdown();
            Object.DestroyImmediate(_manager.gameObject);
        }

        private IEnumerator StartHost(int port)
        {
#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ManagerPrefabPath);
#else
            GameObject prefab = null;
#endif
            Assert.IsNotNull(prefab, "NetworkManager prefab missing");
            _manager = NetworkManagerProvider.Ensure(prefab);
            _manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", TestPorts.For(port));
            Assert.IsTrue(_manager.StartHost());
            for (var i = 0; i < 30 && _manager.LocalClient?.PlayerObject == null; i++) yield return null;
        }

        private NetworkManager.ConnectionApprovalResponse Ask(ulong clientId)
        {
            var response = new NetworkManager.ConnectionApprovalResponse();
            _manager.ConnectionApprovalCallback(new NetworkManager.ConnectionApprovalRequest { ClientNetworkId = clientId }, response);
            return response;
        }

        [UnityTest]
        public IEnumerator AManagerInstantiatedStraightFromThePrefabHasTheSeatRuleInstalled()
        {
#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ManagerPrefabPath);
#else
            GameObject prefab = null;
#endif
            Assert.IsNotNull(prefab, "NetworkManager prefab missing");
            // No provider: any creation path gets the callback, because the prefab carries the installer.
            var instance = Object.Instantiate(prefab);
            _manager = instance.GetComponent<NetworkManager>();
            yield return null;

            Assert.IsTrue(_manager.NetworkConfig.ConnectionApproval);
            Assert.IsNotNull(_manager.ConnectionApprovalCallback, "the installer on the prefab installs the seat rule in Awake");
        }

        [UnityTest]
        public IEnumerator AManagerMadeByTheProviderApprovesTheHostAndSpawnsItsPlayer()
        {
            yield return StartHost(7880);

            Assert.IsTrue(_manager.NetworkConfig.ConnectionApproval);
            Assert.IsNotNull(_manager.ConnectionApprovalCallback, "the provider installs the seat rule");
            Assert.IsNotNull(_manager.LocalClient.PlayerObject, "an approved host still gets its player object");
        }

        [UnityTest]
        public IEnumerator AClientIsApprovedWhileThereIsRoom()
        {
            yield return StartHost(7881);

            var response = Ask(99);
            Assert.IsTrue(response.Approved);
            Assert.IsTrue(response.CreatePlayerObject, "the manager has a player prefab");
        }

        [UnityTest]
        public IEnumerator AClientIsRefusedWithTheFullReasonWhenSixAreConnected()
        {
            yield return StartHost(7882);
            MatchApproval.Install(_manager, () => MatchCapacity.MaxPlayers);

            var response = Ask(99);
            Assert.IsFalse(response.Approved);
            Assert.AreEqual(MatchCapacity.FullReason, response.Reason);
        }

        [UnityTest]
        public IEnumerator ThePlayerPrefabOfTheManagerDecidesWhetherAnApprovedClientGetsAPlayerObject()
        {
            yield return StartHost(7883);
            _manager.NetworkConfig.PlayerPrefab = null;

            Assert.IsFalse(Ask(99).CreatePlayerObject, "the dedicated server spawns its players itself");
        }
    }
}

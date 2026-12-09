using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HexFall.Net;
using HexFall.Player;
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
    // The wizard colors of a real in-process host: the server picks a free color for every wizard that spawns, the
    // wizard's suit wears it, and a color is free again once its wizard is gone. Extra wizards are server-spawned
    // copies of the player prefab (a second client cannot join an in-process host, see NetworkHostSpawnTests).
    public class NetworkWizardColorHostTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab";

        // Always takes the last free color, so the outcome does not depend on luck.
        private sealed class LastFreeRandom : System.Random
        {
            public override int Next(int maxValue) => maxValue - 1;
        }

        private GameObject _managerObject;
        private GameObject _prefab;
        private readonly List<GameObject> _extras = new List<GameObject>();

        [SetUp]
        public void SetUp() => NetworkWizardColor.Randomness = new LastFreeRandom();

        [TearDown]
        public void TearDown()
        {
            NetworkWizardColor.Randomness = new System.Random();
            if (NetworkManager.Singleton != null) NetworkManager.Singleton.Shutdown();
            foreach (var extra in _extras) if (extra != null) Object.DestroyImmediate(extra);
            _extras.Clear();
            if (_managerObject != null) Object.DestroyImmediate(_managerObject);
        }

        private IEnumerator StartHost(int port)
        {
#if UNITY_EDITOR
            _prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#endif
            Assert.IsNotNull(_prefab, "networked wizard prefab missing");
            _managerObject = new GameObject("TestNetworkManager");
            var manager = _managerObject.AddComponent<NetworkManager>();
            var transport = _managerObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", TestPorts.For(port));
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = _prefab };
            Assert.IsTrue(manager.StartHost());
            for (var i = 0; i < 30 && manager.LocalClient?.PlayerObject == null; i++) yield return null;
            Assert.IsNotNull(manager.LocalClient?.PlayerObject, "host player was not spawned");
            yield return null;
        }

        private NetworkWizardColor SpawnExtra()
        {
            var go = Object.Instantiate(_prefab);
            _extras.Add(go);
            go.GetComponent<NetworkObject>().Spawn();
            return go.GetComponent<NetworkWizardColor>();
        }

        [UnityTest]
        public IEnumerator TheHostWizardGetsAColorAndItsSuitWearsIt()
        {
            yield return StartHost(7794);
            var player = NetworkManager.Singleton.LocalClient.PlayerObject;
            var color = player.GetComponent<NetworkWizardColor>();

            Assert.AreEqual(WizardColor.Yellow, color.Color, "the injected random takes the last free color");
            Assert.AreEqual(WizardColor.Yellow, player.GetComponent<WizardSuit>().Color, "the suit wears the color");
            CollectionAssert.Contains(NetworkWizardColor.Spawned, color);
        }

        [UnityTest]
        public IEnumerator TheSuitOfTheNetworkedWizardIsTintedAndTheStaffIsNot()
        {
            yield return StartHost(7798);
            var player = NetworkManager.Singleton.LocalClient.PlayerObject;
            var materials = player.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).ToList();

            var suit = materials.Where(m => m.name == "M_Wizard (Suit)").ToList();
            Assert.IsNotEmpty(suit, "the wizard model's suit renderers are found");
            var expected = WizardPalette.SuitColor(WizardColor.Yellow);
            foreach (var material in suit)
            {
                var tint = material.GetColor(Shader.PropertyToID("_SuitColor"));
                Assert.AreEqual(expected.r, tint.r, 0.001f, "red");
                Assert.AreEqual(expected.g, tint.g, 0.001f, "green");
                Assert.AreEqual(expected.b, tint.b, 0.001f, "blue");
            }
            Assert.IsFalse(materials.Any(m => m.name.StartsWith("M_WizardStaff") && m.name.EndsWith("(Suit)")), "the staff is not recolored");
        }

        [UnityTest]
        public IEnumerator EverySpawnedWizardGetsADistinctColor()
        {
            yield return StartHost(7795);
            for (var i = 0; i < WizardColorAssigner.MaxPlayers - 1; i++) SpawnExtra();
            yield return null;

            Assert.AreEqual(WizardColorAssigner.MaxPlayers, NetworkWizardColor.Spawned.Count);
            var colors = NetworkWizardColor.Spawned.Select(c => c.Color).ToList();
            Assert.AreEqual(WizardColorAssigner.MaxPlayers, colors.Distinct().Count(), "no color repeats");
            foreach (var wizard in NetworkWizardColor.Spawned)
                Assert.AreEqual(wizard.Color, wizard.GetComponent<WizardSuit>().Color, "each suit wears its color");
        }

        [UnityTest]
        public IEnumerator ADespawnedWizardsColorIsFreeAgain()
        {
            yield return StartHost(7796);
            var extras = new List<NetworkWizardColor>();
            for (var i = 0; i < WizardColorAssigner.MaxPlayers - 1; i++) extras.Add(SpawnExtra());
            var freed = extras[2].Color;

            extras[2].GetComponent<NetworkObject>().Despawn(true);
            yield return null;
            Assert.AreEqual(WizardColorAssigner.MaxPlayers - 1, NetworkWizardColor.Spawned.Count);

            var replacement = SpawnExtra();
            Assert.AreEqual(freed, replacement.Color, "the only free color goes to the newcomer");
        }

        [UnityTest]
        public IEnumerator ASeventhWizardKeepsTheDefaultColorAndWarns()
        {
            yield return StartHost(7797);
            for (var i = 0; i < WizardColorAssigner.MaxPlayers - 1; i++) SpawnExtra();

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("no free wizard color"));
            var seventh = SpawnExtra();

            Assert.AreEqual(WizardColor.Blue, seventh.Color);
        }
    }
}

using HexFall.UI;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.Net.Tests
{
    // The dev panel is for a developer who opened the arena scene alone. It must stay hidden on the match server
    // and for a client the menu brought in.
    public class NetworkDevPanelTests
    {
        private GameObject _managerObject;
        private NetworkManager _manager;

        [SetUp]
        public void SetUp()
        {
            _managerObject = new GameObject("PanelTestManager");
            _manager = _managerObject.AddComponent<NetworkManager>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_managerObject != null) Object.DestroyImmediate(_managerObject);
        }

        [Test]
        public void Shows_for_a_developer_with_a_manager_that_nobody_started()
        {
            Assert.IsTrue(NetworkDevBootstrap.ShouldShow(_manager, false));
        }

        [Test]
        public void Hidden_without_a_manager()
        {
            Assert.IsFalse(NetworkDevBootstrap.ShouldShow(null, false));
        }

        [Test]
        public void Hidden_on_the_match_server()
        {
            Assert.IsFalse(NetworkDevBootstrap.ShouldShow(_manager, true));
        }

        [Test]
        public void Hidden_for_a_client_the_menu_started()
        {
            MatchConnection.Attach(_manager, new PlayerSession("Ash_Mage", false), new ConnectionAttempt(3f), null);
            Assert.IsFalse(NetworkDevBootstrap.ShouldShow(_manager, false));
        }
    }
}

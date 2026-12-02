using System.Collections.Generic;
using HexFall.Net;
using HexFall.World.RuneCircles;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The scene is the registry: the server reads the teleport links from the rune circles themselves.
    public class RuneCircleLinkDiscoveryTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private RuneCircle Circle(Vector3 position)
        {
            var go = new GameObject("Circle");
            go.transform.position = position;
            _spawned.Add(go);
            return go.AddComponent<RuneCircle>();
        }

        [Test]
        public void Each_teleport_effect_with_a_destination_becomes_a_link_to_that_circles_arrival_point()
        {
            var a = Circle(new Vector3(1f, 0f, 2f));
            var b = Circle(new Vector3(30f, 3f, -4f));
            a.gameObject.AddComponent<TeleportEffect>().Configure(b, true);

            var links = RuneCircleLinkDiscovery.Discover();

            Assert.AreEqual(1, links.Count);
            var lift = a.GetComponent<TeleportEffect>().ArrivalLift;
            Assert.AreEqual(a.transform.position, links[0].SourceCentre);
            Assert.AreEqual(a.Radius, links[0].SourceRadius, 1e-4f);
            Assert.AreEqual(b.transform.position + Vector3.up * lift, links[0].Destination);
            Assert.AreEqual(a.Gate.cooldownSeconds, links[0].CooldownSeconds, 1e-4f);
        }

        [Test]
        public void An_effect_without_a_destination_or_a_circle_without_an_effect_makes_no_link()
        {
            var a = Circle(Vector3.zero);
            Circle(new Vector3(5f, 0f, 0f));
            a.gameObject.AddComponent<TeleportEffect>();

            Assert.AreEqual(0, RuneCircleLinkDiscovery.Discover().Count);
        }

        [Test]
        public void A_two_way_pair_makes_two_links()
        {
            var a = Circle(Vector3.zero);
            var b = Circle(new Vector3(20f, 0f, 0f));
            a.gameObject.AddComponent<TeleportEffect>().Configure(b, true);
            b.gameObject.AddComponent<TeleportEffect>().Configure(a, true);

            Assert.AreEqual(2, RuneCircleLinkDiscovery.Discover().Count);
        }
    }
}

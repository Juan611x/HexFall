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

        // ---- T5d: a live registry (SceneTeleportLinkSource) ----

        private static readonly Vector3 Lift = Vector3.up * 0.05f;

        [Test]
        public void A_circle_that_appears_after_the_source_was_built_is_found_by_a_rescan()
        {
            var source = new SceneTeleportLinkSource(1f);
            Assert.AreEqual(0, source.Links.Count);

            var a = Circle(Vector3.zero);
            var b = Circle(new Vector3(30f, 0f, 0f));
            a.gameObject.AddComponent<TeleportEffect>().Configure(b, true);
            var authorizer = new TeleportAuthorizer(source, new MovementTuning());

            Assert.IsTrue(authorizer.TryAuthorize(Vector3.zero, new Vector3(30f, 0f, 0f) + Lift, 10d));
            Assert.AreEqual(1, source.Links.Count);
        }

        [Test]
        public void A_circle_that_moved_is_authorized_at_its_current_position_without_a_rescan()
        {
            var a = Circle(Vector3.zero);
            var b = Circle(new Vector3(30f, 0f, 0f));
            a.gameObject.AddComponent<TeleportEffect>().Configure(b, true);
            var source = new SceneTeleportLinkSource(1f);
            source.Rescan(0d);
            var authorizer = new TeleportAuthorizer(source, new MovementTuning());
            Assert.IsTrue(authorizer.TryAuthorize(Vector3.zero, new Vector3(30f, 0f, 0f) + Lift, 1d));

            a.transform.position = new Vector3(0f, 0f, 50f);
            b.transform.position = new Vector3(60f, 0f, 0f);

            Assert.IsFalse(authorizer.TryAuthorize(Vector3.zero, new Vector3(30f, 0f, 0f) + Lift, 20d), "the old spot is no longer a link");
            Assert.IsTrue(authorizer.TryAuthorize(new Vector3(0f, 0f, 50f), new Vector3(60f, 0f, 0f) + Lift, 21d));
        }

        [Test]
        public void Rescans_are_rate_limited()
        {
            var source = new SceneTeleportLinkSource(1f);
            Assert.IsTrue(source.Rescan(10d));
            Assert.IsFalse(source.Rescan(10.5d));
            Assert.IsTrue(source.Rescan(11.1d));
        }

        [Test]
        public void A_circle_added_inside_the_rate_limit_is_found_once_it_expires()
        {
            var source = new SceneTeleportLinkSource(1f);
            var authorizer = new TeleportAuthorizer(source, new MovementTuning());
            Assert.IsFalse(authorizer.TryAuthorize(Vector3.zero, new Vector3(30f, 0f, 0f) + Lift, 10d)); // scans, nothing there

            var a = Circle(Vector3.zero);
            var b = Circle(new Vector3(30f, 0f, 0f));
            a.gameObject.AddComponent<TeleportEffect>().Configure(b, true);

            Assert.IsFalse(authorizer.TryAuthorize(Vector3.zero, new Vector3(30f, 0f, 0f) + Lift, 10.2d));
            Assert.IsTrue(authorizer.TryAuthorize(Vector3.zero, new Vector3(30f, 0f, 0f) + Lift, 11.5d));
        }

        [Test]
        public void A_disabled_or_destroyed_circle_stops_being_a_link()
        {
            var a = Circle(Vector3.zero);
            var b = Circle(new Vector3(30f, 0f, 0f));
            a.gameObject.AddComponent<TeleportEffect>().Configure(b, true);
            var source = new SceneTeleportLinkSource(1f);
            source.Rescan(0d);
            Assert.AreEqual(1, source.Links.Count);

            a.gameObject.SetActive(false);
            Assert.AreEqual(0, source.Links.Count);
            a.gameObject.SetActive(true);
            Object.DestroyImmediate(a.gameObject);
            Assert.AreEqual(0, source.Links.Count);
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

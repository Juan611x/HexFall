using System.Collections.Generic;
using HexFall.Net;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The server's registry check of a declared teleport (T5c): the player must stand on a rune circle and
    // the destination must be that circle's target, whatever the owner claims.
    public class TeleportAuthorizerTests
    {
        private static readonly Vector3 CircleA = new Vector3(0f, 0f, 0f);
        private static readonly Vector3 CircleB = new Vector3(40f, 0f, 0f);
        private static readonly Vector3 Lift = new Vector3(0f, 0.05f, 0f);

        private static TeleportLink Link(Vector3 from, Vector3 to, float cooldown = 0.5f, int id = 0) =>
            new TeleportLink(from, Quaternion.identity, 0.9f, -0.2f, 1f, to + Lift, cooldown, id);

        private static TeleportAuthorizer Authorizer() =>
            new TeleportAuthorizer(new List<TeleportLink> { Link(CircleA, CircleB), Link(CircleB, CircleA) }, new MovementTuning());

        [Test]
        public void A_teleport_from_a_circle_to_its_target_is_accepted()
        {
            Assert.IsTrue(Authorizer().TryAuthorize(CircleA + new Vector3(0.3f, 0.05f, 0f), CircleB + Lift, 0d));
        }

        [Test]
        public void A_destination_that_is_not_the_circles_target_is_rejected()
        {
            Assert.IsFalse(Authorizer().TryAuthorize(CircleA, CircleB + Lift + new Vector3(10f, 0f, 0f), 0d));
            Assert.IsFalse(Authorizer().TryAuthorize(CircleA, CircleB + Lift + new Vector3(0f, 5f, 0f), 0d));
        }

        [Test]
        public void A_teleport_declared_far_from_every_source_circle_is_rejected()
        {
            Assert.IsFalse(Authorizer().TryAuthorize(new Vector3(20f, 0f, 20f), CircleB + Lift, 0d));
        }

        [Test]
        public void A_position_slightly_outside_the_circle_is_tolerated_but_not_far_outside()
        {
            var tuning = new MovementTuning();
            var near = CircleA + new Vector3(0.9f + tuning.teleportSourceTolerance * 0.5f, 0.05f, 0f);
            var far = CircleA + new Vector3(0.9f + tuning.teleportSourceTolerance + 2f, 0.05f, 0f);

            Assert.IsTrue(Authorizer().TryAuthorize(near, CircleB + Lift, 0d));
            Assert.IsFalse(Authorizer().TryAuthorize(far, CircleB + Lift, 0d));
        }

        [Test]
        public void A_destination_a_little_off_the_target_is_tolerated()
        {
            var off = CircleB + Lift + new Vector3(0.3f, 0f, 0f);
            Assert.IsTrue(Authorizer().TryAuthorize(CircleA, off, 0d));
        }

        [Test]
        public void Chained_teleports_to_arbitrary_places_are_rejected()
        {
            var authorizer = Authorizer();
            Assert.IsTrue(authorizer.TryAuthorize(CircleA, CircleB + Lift, 0d));

            // The player now stands at B and keeps declaring 60 m hops every 0.25 s.
            var from = CircleB + Lift;
            for (var i = 1; i <= 20; i++)
            {
                var hop = from + new Vector3(0f, 0f, 60f);
                Assert.IsFalse(authorizer.TryAuthorize(from, hop, i * 0.25d), "hop " + i);
            }
        }

        [Test]
        public void A_circle_cannot_be_used_again_before_its_cooldown()
        {
            var authorizer = Authorizer();
            Assert.IsTrue(authorizer.TryAuthorize(CircleA, CircleB + Lift, 0d));

            Assert.IsFalse(authorizer.TryAuthorize(CircleA, CircleB + Lift, 0.1d));
            Assert.IsTrue(authorizer.TryAuthorize(CircleA, CircleB + Lift, 0.6d));
        }

        [Test]
        public void The_other_circle_is_not_held_by_the_first_ones_cooldown()
        {
            var authorizer = Authorizer();
            Assert.IsTrue(authorizer.TryAuthorize(CircleA, CircleB + Lift, 0d));
            authorizer.Observe(CircleB + new Vector3(5f, 0f, 0f)); // stepped off the arrival circle

            Assert.IsTrue(authorizer.TryAuthorize(CircleB, CircleA + Lift, 0.1d));
        }

        [Test]
        public void Each_player_has_its_own_cooldowns()
        {
            var links = new List<TeleportLink> { Link(CircleA, CircleB) };
            var first = new TeleportAuthorizer(links, new MovementTuning());
            var second = new TeleportAuthorizer(links, new MovementTuning());

            Assert.IsTrue(first.TryAuthorize(CircleA, CircleB + Lift, 0d));
            Assert.IsTrue(second.TryAuthorize(CircleA, CircleB + Lift, 0.05d));
        }

        [Test]
        public void With_no_circles_nothing_is_authorized()
        {
            var authorizer = new TeleportAuthorizer(new List<TeleportLink>(), new MovementTuning());
            Assert.IsFalse(authorizer.TryAuthorize(CircleA, CircleB, 0d));
        }

        // ---- T5d: the server's copy of the gate's "leave the destination circle first" lock ----

        private static readonly Vector3 Arrival = CircleB + Lift;

        [Test]
        public void After_arriving_the_destinations_outgoing_link_is_locked_until_the_player_leaves_its_footprint()
        {
            var authorizer = Authorizer();
            Assert.IsTrue(authorizer.TryAuthorize(CircleA, Arrival, 0d));
            authorizer.Observe(Arrival);

            // Bouncing straight back, even after the circle's own cooldown, is refused while standing on B.
            Assert.IsFalse(authorizer.TryAuthorize(Arrival, CircleA + Lift, 0.4d));
            Assert.IsFalse(authorizer.TryAuthorize(Arrival, CircleA + Lift, 5d));
        }

        [Test]
        public void Stepping_off_the_destination_unlocks_its_link_even_if_the_player_is_back_by_the_next_declaration()
        {
            var authorizer = Authorizer();
            Assert.IsTrue(authorizer.TryAuthorize(CircleA, Arrival, 0d));
            authorizer.Observe(Arrival);

            authorizer.Observe(Arrival + new Vector3(5f, 0f, 0f));
            authorizer.Observe(Arrival);

            Assert.IsTrue(authorizer.TryAuthorize(Arrival, CircleA + Lift, 1d));
        }

        [Test]
        public void The_lock_only_holds_the_destinations_link_not_other_circles()
        {
            var third = new Vector3(0f, 0f, 40f);
            var links = new List<TeleportLink> { Link(CircleA, CircleB), Link(CircleB, CircleA), Link(third, CircleA) };
            var authorizer = new TeleportAuthorizer(links, new MovementTuning());
            Assert.IsTrue(authorizer.TryAuthorize(CircleA, Arrival, 0d));

            Assert.IsTrue(authorizer.TryAuthorize(third, CircleA + Lift, 0.1d));
        }

        [Test]
        public void A_refused_attempt_does_not_lock_anything()
        {
            var authorizer = Authorizer();
            Assert.IsFalse(authorizer.TryAuthorize(CircleA, Arrival + new Vector3(9f, 0f, 0f), 0d));

            Assert.IsTrue(authorizer.TryAuthorize(CircleB, CircleA + Lift, 0.1d));
        }

        // ---- T5d: a registry that changes under the server ----

        private sealed class FakeSource : ITeleportLinkSource
        {
            public readonly List<TeleportLink> Current = new List<TeleportLink>();
            public readonly List<TeleportLink> AfterRescan = new List<TeleportLink>();
            public int Rescans;
            public bool Allow = true;

            public IReadOnlyList<TeleportLink> Links => Current;

            public bool Rescan(double time)
            {
                if (!Allow) return false;
                Rescans++;
                Current.Clear();
                Current.AddRange(AfterRescan);
                return true;
            }
        }

        [Test]
        public void A_declaration_that_matches_no_link_triggers_one_rescan_and_is_retried_against_the_new_links()
        {
            var source = new FakeSource();
            source.AfterRescan.Add(Link(CircleA, CircleB));
            var authorizer = new TeleportAuthorizer(source, new MovementTuning());

            Assert.IsTrue(authorizer.TryAuthorize(CircleA, Arrival, 0d));
            Assert.AreEqual(1, source.Rescans);
        }

        [Test]
        public void No_rescan_happens_when_the_current_links_already_match()
        {
            var source = new FakeSource();
            source.Current.Add(Link(CircleA, CircleB));
            var authorizer = new TeleportAuthorizer(source, new MovementTuning());

            Assert.IsTrue(authorizer.TryAuthorize(CircleA, Arrival, 0d));
            Assert.AreEqual(0, source.Rescans);
        }

        [Test]
        public void A_rescan_the_source_declines_leaves_the_declaration_refused()
        {
            var source = new FakeSource { Allow = false };
            source.AfterRescan.Add(Link(CircleA, CircleB));
            var authorizer = new TeleportAuthorizer(source, new MovementTuning());

            Assert.IsFalse(authorizer.TryAuthorize(CircleA, Arrival, 0d));
            Assert.AreEqual(0, source.Rescans);
        }

        [Test]
        public void A_circles_cooldown_survives_a_rescan_that_reorders_the_links()
        {
            var source = new FakeSource();
            source.Current.Add(Link(CircleB, CircleA, id: 2));
            source.Current.Add(Link(CircleA, CircleB, id: 1));
            var authorizer = new TeleportAuthorizer(source, new MovementTuning());
            Assert.IsTrue(authorizer.TryAuthorize(CircleA, Arrival, 0d));

            source.Current.Reverse();

            Assert.IsFalse(authorizer.TryAuthorize(CircleA, Arrival, 0.1d));
        }

        [Test]
        public void A_rejected_attempt_does_not_use_the_circles_cooldown()
        {
            var authorizer = Authorizer();
            Assert.IsFalse(authorizer.TryAuthorize(CircleA, CircleB + Lift + new Vector3(9f, 0f, 0f), 0d));

            Assert.IsTrue(authorizer.TryAuthorize(CircleA, CircleB + Lift, 0.01d));
        }
    }
}

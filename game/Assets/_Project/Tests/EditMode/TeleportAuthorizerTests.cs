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

        private static TeleportLink Link(Vector3 from, Vector3 to, float cooldown = 0.5f) =>
            new TeleportLink(from, Quaternion.identity, 0.9f, -0.2f, 1f, to + Lift, cooldown);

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

        [Test]
        public void A_rejected_attempt_does_not_use_the_circles_cooldown()
        {
            var authorizer = Authorizer();
            Assert.IsFalse(authorizer.TryAuthorize(CircleA, CircleB + Lift + new Vector3(9f, 0f, 0f), 0d));

            Assert.IsTrue(authorizer.TryAuthorize(CircleA, CircleB + Lift, 0.01d));
        }
    }
}

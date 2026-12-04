using HexFall.Net;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    public class SpawnLayoutTests
    {
        private static readonly Vector3 Centre = new Vector3(10f, 2f, -4f);

        [Test]
        public void Positions_sit_on_a_ring_around_the_centre()
        {
            for (ulong id = 0; id < 8; id++)
            {
                var p = SpawnLayout.PositionFor(id, 8, 5f, Centre);
                var flat = new Vector3(p.x - Centre.x, 0f, p.z - Centre.z);
                Assert.AreEqual(5f, flat.magnitude, 1e-4f);
                Assert.AreEqual(Centre.y, p.y, 1e-6f);
            }
        }

        [Test]
        public void Neighbouring_clients_get_different_positions()
        {
            var a = SpawnLayout.PositionFor(0, 8, 5f, Centre);
            var b = SpawnLayout.PositionFor(1, 8, 5f, Centre);

            Assert.Greater(Vector3.Distance(a, b), 1f);
        }

        [Test]
        public void The_same_client_always_gets_the_same_position()
        {
            Assert.AreEqual(SpawnLayout.PositionFor(3, 8, 5f, Centre), SpawnLayout.PositionFor(3, 8, 5f, Centre));
        }

        [Test]
        public void Client_ids_beyond_the_slot_count_wrap_around()
        {
            Assert.AreEqual(SpawnLayout.PositionFor(2, 8, 5f, Centre), SpawnLayout.PositionFor(10, 8, 5f, Centre));
        }

        [Test]
        public void Yaw_faces_the_centre()
        {
            for (ulong id = 0; id < 8; id++)
            {
                var p = SpawnLayout.PositionFor(id, 8, 5f, Centre);
                var forward = Quaternion.Euler(0f, SpawnLayout.YawFor(id, 8), 0f) * Vector3.forward;
                var toCentre = new Vector3(Centre.x - p.x, 0f, Centre.z - p.z).normalized;
                Assert.AreEqual(1f, Vector3.Dot(forward, toCentre), 1e-4f);
            }
        }

        [Test]
        public void A_single_slot_is_still_valid()
        {
            var p = SpawnLayout.PositionFor(5, 1, 5f, Centre);

            Assert.AreEqual(5f, new Vector3(p.x - Centre.x, 0f, p.z - Centre.z).magnitude, 1e-4f);
        }

        [Test]
        public void First_free_slot_is_zero_when_nobody_holds_one()
        {
            Assert.AreEqual(0, SpawnLayout.FirstFreeSlot(new int[0], 8));
        }

        [Test]
        public void First_free_slot_skips_taken_slots_in_order()
        {
            Assert.AreEqual(2, SpawnLayout.FirstFreeSlot(new[] { 0, 1 }, 8));
        }

        [Test]
        public void First_free_slot_fills_a_gap_left_by_a_departed_player()
        {
            Assert.AreEqual(1, SpawnLayout.FirstFreeSlot(new[] { 0, 2, 3 }, 8));
        }

        [Test]
        public void Reconnected_clients_with_colliding_ids_never_share_a_slot()
        {
            var first = SpawnLayout.FirstFreeSlot(new[] { 0, 2 }, 8);
            var second = SpawnLayout.FirstFreeSlot(new[] { 0, 2, first }, 8);

            Assert.AreNotEqual(first, second);
        }

        [Test]
        public void When_every_slot_is_taken_the_allocator_wraps_by_occupancy()
        {
            var all = new[] { 0, 1, 2, 3 };

            Assert.AreEqual(0, SpawnLayout.FirstFreeSlot(all, 4));
            Assert.AreEqual(1, SpawnLayout.FirstFreeSlot(new[] { 0, 1, 2, 3, 0 }, 4));
        }

        [Test]
        public void Slots_outside_the_range_are_ignored_by_the_allocator()
        {
            Assert.AreEqual(0, SpawnLayout.FirstFreeSlot(new[] { -1, 9 }, 8));
        }

        [Test]
        public void Slot_positions_match_the_client_id_positions_for_the_same_index()
        {
            Assert.AreEqual(SpawnLayout.PositionFor(3, 8, 5f, Centre), SpawnLayout.PositionForSlot(3, 8, 5f, Centre));
            Assert.AreEqual(SpawnLayout.YawFor(3, 8), SpawnLayout.YawForSlot(3, 8), 1e-4f);
        }
    }
}

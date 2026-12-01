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
    }
}

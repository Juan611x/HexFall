using HexFall.Net;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    public class SpawnChooserTests
    {
        // Four slots on the corners of a square.
        private static readonly Vector3[] Slots =
        {
            new Vector3(0f, 0f, 4f), new Vector3(4f, 0f, 0f), new Vector3(0f, 0f, -4f), new Vector3(-4f, 0f, 0f),
        };

        [Test]
        public void With_nobody_alive_the_slot_after_the_previous_one_is_used()
        {
            Assert.AreEqual(1, SpawnChooser.Choose(Slots, new Vector3[0], 0));
            Assert.AreEqual(0, SpawnChooser.Choose(Slots, new Vector3[0], 3), "wraps");
            Assert.AreEqual(0, SpawnChooser.Choose(Slots, new Vector3[0], -1), "no previous slot");
        }

        [Test]
        public void The_slot_farthest_from_every_living_player_wins()
        {
            // One player on slot 0 and one close to slot 1: slot 2 (0,-4) is 5 m from the second, slot 3 (-4,0) 5.7 m from the first.
            var living = new[] { new Vector3(0f, 0f, 4f), new Vector3(3f, 0f, 0f) };

            Assert.AreEqual(3, SpawnChooser.Choose(Slots, living, 0));
        }

        [Test]
        public void Distance_is_measured_on_the_ground_plane()
        {
            // A player hovering far above slot 2 still crowds it.
            var living = new[] { new Vector3(0f, 50f, -4f), new Vector3(4f, 0f, 0f), new Vector3(0f, 0f, 4f) };

            Assert.AreEqual(3, SpawnChooser.Choose(Slots, living, 0));
        }

        [Test]
        public void A_tie_goes_to_the_first_slot_after_the_previous_one()
        {
            // One player in the centre: every slot is equally far.
            var living = new[] { Vector3.zero };

            Assert.AreEqual(2, SpawnChooser.Choose(Slots, living, 1));
            Assert.AreEqual(0, SpawnChooser.Choose(Slots, living, 3));
        }

        [Test]
        public void No_slots_gives_no_choice()
        {
            Assert.AreEqual(-1, SpawnChooser.Choose(new Vector3[0], new Vector3[0], 0));
        }
    }
}

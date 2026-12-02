using System.Collections.Generic;
using UnityEngine;

namespace HexFall.Net
{
    // Deterministic spawn spots: clients take slots on a ring around a centre, in client id order, and face
    // the centre, so players never start inside each other.
    public static class SpawnLayout
    {
        public static Vector3 PositionFor(ulong clientId, int slots, float radius, Vector3 centre)
        {
            var angle = AngleFor(clientId, slots) * Mathf.Deg2Rad;
            return centre + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
        }

        // Yaw (degrees) that looks from the slot towards the centre.
        public static float YawFor(ulong clientId, int slots) => AngleFor(clientId, slots) + 180f;

        // Position and yaw of an explicit slot index (wrapped into range), as handed out by FirstFreeSlot.
        public static Vector3 PositionForSlot(int slot, int slots, float radius, Vector3 centre)
        {
            var angle = AngleForSlot(slot, slots) * Mathf.Deg2Rad;
            return centre + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
        }

        public static float YawForSlot(int slot, int slots) => AngleForSlot(slot, slots) + 180f;

        // First slot index not held by anyone. Indices outside 0..slots-1 are ignored. When every slot is held
        // the result wraps by occupancy (held count modulo slots), so a full ring still hands out a
        // deterministic, spread-out slot instead of failing.
        public static int FirstFreeSlot(IReadOnlyCollection<int> occupied, int slots)
        {
            var count = Mathf.Max(1, slots);
            var held = new HashSet<int>();
            foreach (var slot in occupied)
                if (slot >= 0 && slot < count) held.Add(slot);

            for (var i = 0; i < count; i++)
                if (!held.Contains(i)) return i;

            return occupied.Count % count;
        }

        private static float AngleFor(ulong clientId, int slots) =>
            AngleForSlot((int)(clientId % (ulong)Mathf.Max(1, slots)), slots);

        private static float AngleForSlot(int slot, int slots)
        {
            var count = Mathf.Max(1, slots);
            return ((slot % count) + count) % count * 360f / count;
        }
    }
}

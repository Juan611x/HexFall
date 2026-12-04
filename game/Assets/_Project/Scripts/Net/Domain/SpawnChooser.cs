using System.Collections.Generic;
using UnityEngine;

namespace HexFall.Net
{
    // Where a player comes back: the slot whose nearest living player is the farthest away, measured on the
    // ground plane, so a respawn never lands on top of a fight. With nobody alive to avoid, or a tie, the
    // first slot after the one used last wins, so the ring is walked in order. -1 when there are no slots.
    public static class SpawnChooser
    {
        public static int Choose(IReadOnlyList<Vector3> slots, IReadOnlyList<Vector3> living, int previousSlot)
        {
            var count = slots.Count;
            if (count == 0) return -1;

            var best = -1;
            var bestDistance = float.NegativeInfinity;
            // Start after the previous slot so equal distances resolve to the next one in ring order.
            for (var step = 1; step <= count; step++)
            {
                var slot = (((previousSlot + step) % count) + count) % count;
                var distance = NearestSquared(slots[slot], living);
                if (distance > bestDistance)
                {
                    bestDistance = distance;
                    best = slot;
                }
            }
            return best;
        }

        private static float NearestSquared(Vector3 slot, IReadOnlyList<Vector3> living)
        {
            if (living.Count == 0) return 0f;
            var nearest = float.PositiveInfinity;
            foreach (var other in living)
            {
                var dx = other.x - slot.x;
                var dz = other.z - slot.z;
                nearest = Mathf.Min(nearest, dx * dx + dz * dz);
            }
            return nearest;
        }
    }
}

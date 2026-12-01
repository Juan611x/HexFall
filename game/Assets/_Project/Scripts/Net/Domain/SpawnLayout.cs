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

        private static float AngleFor(ulong clientId, int slots)
        {
            var count = Mathf.Max(1, slots);
            return (int)(clientId % (ulong)count) * 360f / count;
        }
    }
}

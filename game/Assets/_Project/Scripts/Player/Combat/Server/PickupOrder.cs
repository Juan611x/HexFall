using System.Collections.Generic;

namespace HexFall.Player.Server
{
    // The order that gives a level's pickups their ids. A pickup's id is its place in the list sorted by where it
    // sits in the scene hierarchy: its path of sibling indices from the scene root. The server and every client
    // load the same scene, so they compute the same paths and the same ids, with no hashing (nothing can
    // collide) and nothing to author. Adding or moving a pickup in the scene changes the ids, which is fine:
    // client and server always build from the same build.
    public static class PickupOrder
    {
        // Lexicographic over the path; a path that is a prefix of another comes first.
        public static int Compare(IReadOnlyList<int> a, IReadOnlyList<int> b)
        {
            var shared = System.Math.Min(a.Count, b.Count);
            for (var i = 0; i < shared; i++)
            {
                if (a[i] != b[i]) return a[i] < b[i] ? -1 : 1;
            }
            return a.Count.CompareTo(b.Count);
        }
    }
}

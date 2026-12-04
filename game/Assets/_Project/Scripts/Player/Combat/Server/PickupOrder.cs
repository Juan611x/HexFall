using System.Collections.Generic;
using System.Linq;

namespace HexFall.Player.Server
{
    // The full sort key of one pickup (see PickupOrder).
    public readonly struct PickupKey
    {
        public readonly int SceneBuildIndex;
        public readonly string ScenePath;
        public readonly IReadOnlyList<int> Path;
        public readonly int ComponentOrder;

        public PickupKey(int sceneBuildIndex, string scenePath, IReadOnlyList<int> path, int componentOrder)
        {
            SceneBuildIndex = sceneBuildIndex;
            ScenePath = scenePath ?? string.Empty;
            Path = path;
            ComponentOrder = componentOrder;
        }
    }

    // The order that gives a level's pickups their ids. A pickup's id is its place in the list sorted by a total
    // order: the scene it lives in (build index, then scene path), then where it sits in the scene hierarchy (its
    // path of sibling indices from the scene root), then its place among the components of its own object (an
    // object may carry both a Pickup and a SpellPickup). The server and every client load the same scenes, so
    // they compute the same keys and the same ids, with no hashing (nothing can collide) and nothing to author.
    // The sort is stable, so keys that are still equal keep their discovery order, but equal keys are a true
    // duplicate (FirstDuplicate) and the caller reports them. Adding or moving a pickup in the scene changes
    // the ids, which is fine: client and server always build from the same build.
    public static class PickupOrder
    {
        public static int Compare(PickupKey a, PickupKey b)
        {
            var scene = a.SceneBuildIndex.CompareTo(b.SceneBuildIndex);
            if (scene != 0) return scene;
            scene = string.CompareOrdinal(a.ScenePath, b.ScenePath);
            if (scene != 0) return scene;
            var path = Compare(a.Path, b.Path);
            return path != 0 ? path : a.ComponentOrder.CompareTo(b.ComponentOrder);
        }

        // Stable: items with equal keys stay in the order they were given.
        public static List<(PickupKey Key, T Item)> Sorted<T>(IEnumerable<(PickupKey Key, T Item)> items) =>
            items.OrderBy(item => item.Key, Comparer<PickupKey>.Create(Compare)).ToList();

        // Index of the first key equal to the one before it in a sorted list; -1 when every key is distinct.
        public static int FirstDuplicate(IReadOnlyList<PickupKey> sorted)
        {
            for (var i = 1; i < sorted.Count; i++)
                if (Compare(sorted[i - 1], sorted[i]) == 0) return i;
            return -1;
        }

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

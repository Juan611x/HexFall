using System.Collections.Generic;
using System.Linq;
using HexFall.Player.Server;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // Pickup ids are positions in a total order: scene, then hierarchy path, then component order. A tie on the
    // path alone (two pickup components on one object, roots in two loaded scenes) used to be left to an
    // unstable sort, so two discovery passes could disagree.
    public class PickupOrderTotalOrderTests
    {
        private static PickupKey Key(int scene, string scenePath, int component, params int[] path) =>
            new PickupKey(scene, scenePath, path, component);

        private static List<(PickupKey Key, string Item)> Items(params (PickupKey, string)[] items) => items.ToList();

        private static string[] Ids(IEnumerable<(PickupKey Key, string Item)> items) => PickupOrder.Sorted(items).Select(i => i.Item).ToArray();

        [Test]
        public void Components_of_one_object_are_ordered_by_their_component_order()
        {
            var a = (Key(0, "A", 2, 0, 1), "second");
            var b = (Key(0, "A", 1, 0, 1), "first");

            CollectionAssert.AreEqual(new[] { "first", "second" }, Ids(Items(a, b)));
            CollectionAssert.AreEqual(new[] { "first", "second" }, Ids(Items(b, a)), "whatever the discovery order");
        }

        [Test]
        public void The_same_path_in_two_scenes_is_ordered_by_build_index_then_scene_path()
        {
            var one = (Key(1, "Assets/B.unity", 0, 0), "build 1");
            var zero = (Key(0, "Assets/Z.unity", 0, 0), "build 0");
            var unbuiltA = (Key(-1, "Assets/A.unity", 0, 0), "unbuilt A");
            var unbuiltB = (Key(-1, "Assets/B.unity", 0, 0), "unbuilt B");

            var forward = Ids(Items(one, zero, unbuiltB, unbuiltA));
            var backward = Ids(Items(unbuiltA, unbuiltB, zero, one));

            CollectionAssert.AreEqual(forward, backward);
            Assert.Less(System.Array.IndexOf(forward, "build 0"), System.Array.IndexOf(forward, "build 1"));
            Assert.Less(System.Array.IndexOf(forward, "unbuilt A"), System.Array.IndexOf(forward, "unbuilt B"));
        }

        [Test]
        public void The_scene_comes_before_the_path()
        {
            var deepFirstScene = (Key(0, "A", 0, 9, 9), "scene 0, path 9.9");
            var shallowSecondScene = (Key(1, "B", 0, 0), "scene 1, path 0");

            CollectionAssert.AreEqual(new[] { "scene 0, path 9.9", "scene 1, path 0" }, Ids(Items(shallowSecondScene, deepFirstScene)));
        }

        [Test]
        public void Two_discovery_passes_in_different_orders_give_identical_ids()
        {
            var items = new List<(PickupKey, string)>();
            for (var scene = 0; scene < 2; scene++)
                for (var branch = 0; branch < 3; branch++)
                    for (var component = 0; component < 2; component++)
                        items.Add((Key(scene, "S" + scene, component, branch, 0), $"{scene}/{branch}/{component}"));

            var first = Ids(items);
            var reversed = Ids(Enumerable.Reverse(items));
            var rotated = Ids(items.Skip(5).Concat(items.Take(5)));

            CollectionAssert.AreEqual(first, reversed);
            CollectionAssert.AreEqual(first, rotated);
            Assert.AreEqual(items.Count, first.Distinct().Count());
        }

        [Test]
        public void Equal_keys_keep_their_discovery_order_the_sort_is_stable()
        {
            var one = (Key(0, "A", 0, 1), "found first");
            var two = (Key(0, "A", 0, 1), "found second");

            CollectionAssert.AreEqual(new[] { "found first", "found second" }, Ids(Items(one, two)));
        }

        [Test]
        public void A_true_duplicate_key_is_reported_by_its_position()
        {
            var sorted = PickupOrder.Sorted(Items(
                (Key(0, "A", 0, 0), "a"), (Key(0, "A", 0, 1), "b"), (Key(0, "A", 0, 1), "c"))).Select(i => i.Key).ToList();

            Assert.AreEqual(2, PickupOrder.FirstDuplicate(sorted), "the second of the pair");
        }

        [Test]
        public void Distinct_keys_have_no_duplicate()
        {
            var sorted = PickupOrder.Sorted(Items((Key(0, "A", 0, 0), "a"), (Key(0, "A", 1, 0), "b"))).Select(i => i.Key).ToList();

            Assert.AreEqual(-1, PickupOrder.FirstDuplicate(sorted));
        }
    }
}

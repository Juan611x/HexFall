using System.Collections.Generic;
using HexFall.Player;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // Impact marks: placed on the surface, randomised once, held, faded and then gone; capped per kind.
    public class SurfaceMarkTests
    {
        private readonly List<Object> _made = new List<Object>();

        [SetUp]
        public void SetUp() => SurfaceMark.ClearRegistry();

        [TearDown]
        public void TearDown()
        {
            SurfaceMark.ClearRegistry();
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        // Spawned the way Bolt does it: forward = surface normal. Edit mode does not run OnEnable, so Begin is called by hand.
        private SurfaceMark NewMark(string kind = "default", int seed = 1, Vector3? normal = null, Vector3? at = null,
            int cap = 24, float lift = 0.01f, float min = 1f, float max = 1f, bool roll = true)
        {
            var go = new GameObject("Mark");
            _made.Add(go);
            go.transform.SetPositionAndRotation(at ?? Vector3.zero, Quaternion.LookRotation(normal ?? Vector3.up));
            var mark = go.AddComponent<SurfaceMark>();
            mark.kind = kind;
            mark.maxPerKind = cap;
            mark.lift = lift;
            mark.minSize = min;
            mark.maxSize = max;
            mark.randomRoll = roll;
            mark.Begin(new System.Random(seed));
            return mark;
        }

        [Test]
        public void MarkFade_is_opaque_during_hold_then_fades_to_zero()
        {
            Assert.AreEqual(1f, MarkFade.Alpha(0f, 2f, 1f), 1e-5f);
            Assert.AreEqual(1f, MarkFade.Alpha(2f, 2f, 1f), 1e-5f);
            Assert.AreEqual(0.5f, MarkFade.Alpha(2.5f, 2f, 1f), 1e-5f);
            Assert.AreEqual(0f, MarkFade.Alpha(3f, 2f, 1f), 1e-5f);
            Assert.AreEqual(0f, MarkFade.Alpha(9f, 2f, 1f), 1e-5f);
            Assert.IsFalse(MarkFade.IsDone(2.9f, 2f, 1f));
            Assert.IsTrue(MarkFade.IsDone(3f, 2f, 1f));
        }

        [Test]
        public void MarkFade_with_no_fade_time_cuts_at_the_end_of_the_hold()
        {
            Assert.AreEqual(1f, MarkFade.Alpha(1.9f, 2f, 0f), 1e-5f);
            Assert.AreEqual(0f, MarkFade.Alpha(2f, 2f, 0f), 1e-5f);
            Assert.IsTrue(MarkFade.IsDone(2f, 2f, 0f));
        }

        [Test]
        public void It_lifts_itself_along_the_normal()
        {
            var mark = NewMark(normal: Vector3.up, at: new Vector3(1f, 2f, 3f), lift: 0.05f);
            Assert.AreEqual(1f, mark.transform.position.x, 1e-5f);
            Assert.AreEqual(2.05f, mark.transform.position.y, 1e-5f);
            Assert.AreEqual(3f, mark.transform.position.z, 1e-5f);
        }

        [Test]
        public void The_default_lift_is_a_centimetre()
        {
            var go = new GameObject("M");
            _made.Add(go);
            go.transform.rotation = Quaternion.LookRotation(Vector3.up);
            var mark = go.AddComponent<SurfaceMark>();
            mark.Begin(new System.Random(1));
            Assert.AreEqual(0.01f, go.transform.position.y, 1e-5f);
        }

        [Test]
        public void Its_size_stays_within_the_range_and_is_uniform()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var m = NewMark(kind: "size" + seed, seed: seed, min: 0.5f, max: 1.5f);
                var s = m.transform.localScale;
                Assert.GreaterOrEqual(s.x, 0.5f - 1e-5f);
                Assert.LessOrEqual(s.x, 1.5f + 1e-5f);
                Assert.AreEqual(s.x, s.y, 1e-5f);
                Assert.AreEqual(s.x, s.z, 1e-5f);
            }
        }

        [Test]
        public void The_roll_is_deterministic_for_a_seed_and_keeps_forward_on_the_normal()
        {
            var a = NewMark(kind: "a", seed: 7, normal: Vector3.right);
            var b = NewMark(kind: "b", seed: 7, normal: Vector3.right);
            var c = NewMark(kind: "c", seed: 8, normal: Vector3.right);
            Assert.AreEqual(0f, Quaternion.Angle(a.transform.rotation, b.transform.rotation), 1e-3f);
            Assert.Greater(Quaternion.Angle(a.transform.rotation, c.transform.rotation), 0.1f, "another seed rolls differently");
            Assert.AreEqual(1f, Vector3.Dot(a.transform.forward, Vector3.right), 1e-4f);
        }

        [Test]
        public void With_randomRoll_off_the_spawn_rotation_is_kept()
        {
            var rot = Quaternion.LookRotation(Vector3.forward);
            var m = NewMark(normal: Vector3.forward, roll: false);
            Assert.AreEqual(0f, Quaternion.Angle(rot, m.transform.rotation), 1e-3f);
        }

        [Test]
        public void It_holds_fades_and_is_destroyed_at_the_end()
        {
            var mark = NewMark();
            mark.holdSeconds = 2f;
            mark.fadeSeconds = 1f;
            var go = mark.gameObject;

            mark.Advance(1.5f);
            Assert.AreEqual(1f, mark.Alpha, 1e-5f, "full alpha while holding");
            mark.Advance(1f);
            Assert.AreEqual(0.5f, mark.Alpha, 1e-5f, "half way through the fade");
            Assert.IsTrue(go != null);
            mark.Advance(0.6f);
            Assert.IsTrue(go == null, "gone after the fade");
        }

        [Test]
        public void It_writes_the_alpha_to_a_property_block_without_touching_the_material()
        {
            var go = new GameObject("Mark");
            _made.Add(go);
            var mark = go.AddComponent<SurfaceMark>();
            var quad = new GameObject("Quad");
            quad.transform.SetParent(go.transform, false);
            var r = quad.AddComponent<MeshRenderer>();
            var mat = new Material(Shader.Find("Sprites/Default"));
            _made.Add(mat);
            r.sharedMaterial = mat;
            mark.holdSeconds = 0f;
            mark.fadeSeconds = 2f;
            mark.Begin(new System.Random(1));

            mark.Advance(1f);

            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            Assert.AreEqual(0.5f, block.GetColor("_Color").a, 1e-3f);
            Assert.AreEqual(0.5f, block.GetColor("_BaseColor").a, 1e-3f);
            Assert.AreSame(mat, r.sharedMaterial, "no material instance");
        }

        [Test]
        public void A_faded_mark_leaves_the_registry_under_the_kind_it_registered_with()
        {
            var mark = NewMark("burn");
            mark.holdSeconds = 0f;
            mark.fadeSeconds = 1f;
            Assert.AreEqual(1, SurfaceMark.RegisteredCount("burn"), "setup");
            mark.kind = "crack"; // renamed after it registered

            mark.Advance(2f);

            Assert.AreEqual(0, SurfaceMark.RegisteredCount("burn"), "unregistered without relying on the null prune");
        }

        [Test]
        public void A_null_kind_is_counted_as_the_default_kind()
        {
            NewMark(kind: null);

            Assert.AreEqual(1, SurfaceMark.LiveCount(null));
            Assert.AreEqual(1, SurfaceMark.LiveCount("default"));
        }

        [Test]
        public void Beyond_the_cap_the_oldest_of_the_same_kind_is_destroyed()
        {
            var a = NewMark("burn", seed: 1, cap: 2);
            var b = NewMark("burn", seed: 2, cap: 2);
            var other = NewMark("crack", seed: 3, cap: 2);
            Assert.AreEqual(2, SurfaceMark.LiveCount("burn"), "setup");

            var c = NewMark("burn", seed: 4, cap: 2);

            Assert.IsTrue(a == null, "the oldest burn is culled");
            Assert.IsTrue(b != null);
            Assert.IsTrue(c != null, "the newest survives");
            Assert.IsTrue(other != null, "another kind is untouched");
            Assert.AreEqual(2, SurfaceMark.LiveCount("burn"));
            Assert.AreEqual(1, SurfaceMark.LiveCount("crack"));
        }

        [Test]
        public void A_bad_dt_is_ignored()
        {
            var mark = NewMark();
            mark.holdSeconds = 1f;
            mark.fadeSeconds = 1f;
            mark.Advance(float.NaN);
            mark.Advance(float.PositiveInfinity);
            mark.Advance(-5f);
            Assert.AreEqual(0f, mark.Elapsed, 1e-6f);
            Assert.IsTrue(mark.gameObject != null);
        }
    }
}

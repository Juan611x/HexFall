using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using HexFall.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace HexFall.UI.Tests
{
    // The rock chunks that orbit the earth orb: a pure seeded low-poly rock mesh generator (RockChunkMesh), a pure orbit
    // model (RockOrbit: FlameCardScheduler for staggered life/fade/height/radius plus per-chunk speed, tumble and bob) and
    // the RockChunks adapter that drives pooled MeshRenderers from it.
    public class RockChunksTests
    {
        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private Mesh Rock(int seed, float radius = 0.5f, int subdivisions = 1, float jitter = 0.25f)
        {
            var mesh = RockChunkMesh.Create(seed, radius, subdivisions, jitter);
            _made.Add(mesh);
            return mesh;
        }

        private static Vector3 Weld(Vector3 v) => new Vector3(Mathf.Round(v.x * 1e4f), Mathf.Round(v.y * 1e4f), Mathf.Round(v.z * 1e4f));

        // ---- rock mesh -------------------------------------------------------------------------------------------

        [Test]
        public void Rock_has_the_expected_vertex_and_triangle_counts_per_subdivision()
        {
            foreach (var (sub, tris) in new[] { (0, 20), (1, 80), (2, 320) })
            {
                var mesh = Rock(3, 0.5f, sub);
                Assert.AreEqual(tris * 3, mesh.triangles.Length, "indices at subdivision " + sub);
                Assert.AreEqual(tris * 3, mesh.vertexCount, "flat shaded: three own vertices per triangle at subdivision " + sub);
            }
        }

        [Test]
        public void Rock_stays_inside_the_requested_size_and_is_not_collapsed()
        {
            for (int seed = 0; seed < 25; seed++)
            {
                var mesh = Rock(seed, 0.4f, 1, 0.3f);
                float max = mesh.vertices.Max(v => v.magnitude);
                float min = mesh.vertices.Min(v => v.magnitude);
                Assert.LessOrEqual(max, 0.4f + 1e-4f, "seed " + seed + ": every vertex within the radius");
                Assert.Greater(max, 0.4f * 0.6f, "seed " + seed + ": not collapsed");
                Assert.Greater(min, 0.05f, "seed " + seed + ": no vertex at the centre");
                Assert.LessOrEqual(mesh.bounds.extents.magnitude, 0.4f * 1.75f, "bounds inside the size");
            }
        }

        [Test]
        public void Rock_is_deterministic_per_seed_and_differs_between_seeds()
        {
            CollectionAssert.AreEqual(Rock(11).vertices, Rock(11).vertices);
            CollectionAssert.AreEqual(Rock(11).triangles, Rock(11).triangles);
            CollectionAssert.AreNotEqual(Rock(11).vertices, Rock(12).vertices);
        }

        [Test]
        public void Rock_is_a_closed_watertight_surface_with_consistent_winding()
        {
            for (int seed = 0; seed < 10; seed++)
            {
                foreach (var sub in new[] { 0, 1, 2 })
                {
                    var mesh = Rock(seed, 0.5f, sub);
                    var v = mesh.vertices;
                    var t = mesh.triangles;
                    var directed = new Dictionary<(Vector3, Vector3), int>();
                    var welded = new HashSet<Vector3>();
                    for (int i = 0; i < t.Length; i += 3)
                        for (int k = 0; k < 3; k++)
                        {
                            var a = Weld(v[t[i + k]]);
                            var b = Weld(v[t[i + (k + 1) % 3]]);
                            welded.Add(a);
                            directed.TryGetValue((a, b), out int n);
                            directed[(a, b)] = n + 1;
                        }

                    foreach (var kv in directed)
                    {
                        Assert.AreEqual(1, kv.Value, "each directed edge once (seed " + seed + " sub " + sub + ")");
                        Assert.IsTrue(directed.ContainsKey((kv.Key.Item2, kv.Key.Item1)), "its reverse exists: the surface is closed");
                    }

                    int faces = t.Length / 3;
                    int edges = directed.Count / 2;
                    Assert.AreEqual(2, welded.Count - edges + faces, "Euler characteristic of a sphere (seed " + seed + " sub " + sub + ")");
                }
            }
        }

        [Test]
        public void Rock_triangles_are_valid_outward_facing_and_flat_shaded()
        {
            var mesh = Rock(5, 0.5f, 1, 0.3f);
            var v = mesh.vertices;
            var n = mesh.normals;
            var t = mesh.triangles;
            Assert.AreEqual(v.Length, n.Length);
            Assert.IsTrue(v.All(p => !float.IsNaN(p.x + p.y + p.z) && !float.IsInfinity(p.x + p.y + p.z)));
            Assert.IsTrue(t.All(i => i >= 0 && i < v.Length));
            for (int i = 0; i < t.Length; i += 3)
            {
                var a = v[t[i]];
                var b = v[t[i + 1]];
                var c = v[t[i + 2]];
                var cross = Vector3.Cross(b - a, c - a);
                Assert.Greater(cross.magnitude * 0.5f, 1e-5f, "no degenerate triangle " + i / 3);
                var faceNormal = cross.normalized;
                Assert.Greater(Vector3.Dot(faceNormal, (a + b + c) / 3f), 0f, "faces outward " + i / 3);
                for (int k = 0; k < 3; k++)
                {
                    Assert.AreEqual(1f, n[t[i + k]].magnitude, 1e-3f, "unit normal");
                    Assert.Greater(Vector3.Dot(n[t[i + k]], faceNormal), 0.999f, "flat: the vertex normal is the face normal");
                }
            }
        }

        [Test]
        public void Rock_jitter_zero_is_a_regular_shape_and_jitter_makes_it_irregular()
        {
            float Spread(Mesh m) => m.vertices.Max(p => p.magnitude) - m.vertices.Min(p => p.magnitude);
            Assert.Less(Spread(Rock(2, 0.5f, 1, 0f)), Spread(Rock(2, 0.5f, 1, 0.4f)));
        }

        [Test]
        public void Rock_rejects_bad_arguments()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => RockChunkMesh.Create(1, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => RockChunkMesh.Create(1, float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => RockChunkMesh.Create(1, 0.5f, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => RockChunkMesh.Create(1, 0.5f, 4));
            Assert.Throws<ArgumentOutOfRangeException>(() => RockChunkMesh.Create(1, 0.5f, 1, -0.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => RockChunkMesh.Create(1, 0.5f, 1, 0.9f));
        }

        // ---- orbit model -----------------------------------------------------------------------------------------

        [Test]
        public void Orbit_validates_its_arguments()
        {
            Assert.Throws<ArgumentNullException>(() => new RockOrbit(null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RockOrbit(new Random(1), count: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RockOrbit(new Random(1), count: RockOrbit.MaxChunks + 1));
            Assert.Throws<ArgumentException>(() => new RockOrbit(new Random(1), minSpeedDegrees: 50f, maxSpeedDegrees: 10f));
            Assert.Throws<ArgumentException>(() => new RockOrbit(new Random(1), minSpeedDegrees: -1f));
            Assert.Throws<ArgumentException>(() => new RockOrbit(new Random(1), minSpeedDegrees: float.NaN));
            Assert.Throws<ArgumentException>(() => new RockOrbit(new Random(1), minTumbleDegrees: 50f, maxTumbleDegrees: 10f));
            Assert.Throws<ArgumentException>(() => new RockOrbit(new Random(1), bobAmplitude: -0.1f));
            Assert.Throws<ArgumentException>(() => new RockOrbit(new Random(1), bobHz: float.PositiveInfinity));
            Assert.Throws<ArgumentException>(() => new RockOrbit(new Random(1), minLifetime: 0f));
        }

        [Test]
        public void Orbit_keeps_the_requested_number_of_chunks_with_the_state_inside_its_ranges()
        {
            var orbit = new RockOrbit(new Random(4), count: 6, minSpeedDegrees: 20f, maxSpeedDegrees: 60f,
                minHeight: -0.4f, maxHeight: 0.6f, minRadius: 1.4f, maxRadius: 1.9f, bobAmplitude: 0.05f);
            Assert.AreEqual(6, orbit.Chunks.Count);
            for (int step = 0; step < 3000; step++)
            {
                orbit.Tick(1f / 60f);
                foreach (var c in orbit.Chunks)
                {
                    Assert.That(c.Fade, Is.InRange(0f, 1f));
                    Assert.That(c.Scale, Is.InRange(0f, 1f));
                    Assert.That(c.AngleDegrees, Is.InRange(0f, 360f));
                    Assert.That(Mathf.Abs(c.AngularSpeedDegrees), Is.InRange(20f - 1e-3f, 60f + 1e-3f));
                    Assert.That(c.Height, Is.InRange(-0.4f - 1e-4f, 0.6f + 1e-4f));
                    Assert.That(c.Radius, Is.InRange(1.4f - 1e-4f, 1.9f + 1e-4f));
                    Assert.That(Mathf.Abs(c.Bob), Is.LessThanOrEqualTo(0.05f + 1e-5f));
                    float axis = c.TumbleAxisX * c.TumbleAxisX + c.TumbleAxisY * c.TumbleAxisY + c.TumbleAxisZ * c.TumbleAxisZ;
                    Assert.AreEqual(1f, axis, 1e-3f, "unit tumble axis");
                }
            }
        }

        [Test]
        public void Orbit_chunks_differ_in_height_radius_and_speed()
        {
            var orbit = new RockOrbit(new Random(9), count: 6);
            var heights = orbit.Chunks.Select(c => Mathf.Round(c.Height * 100f)).Distinct().Count();
            var radii = orbit.Chunks.Select(c => Mathf.Round(c.Radius * 100f)).Distinct().Count();
            var speeds = orbit.Chunks.Select(c => Mathf.Round(Mathf.Abs(c.AngularSpeedDegrees))).Distinct().Count();
            Assert.GreaterOrEqual(heights, 4, "different heights");
            Assert.GreaterOrEqual(radii, 4, "different radii");
            Assert.GreaterOrEqual(speeds, 4, "different speeds");
        }

        [Test]
        public void Orbit_angle_advances_at_the_chunk_speed_and_never_jumps_inside_a_life()
        {
            var orbit = new RockOrbit(new Random(6), count: 5);
            var previous = orbit.Chunks.Select(c => c.AngleDegrees).ToArray();
            var generation = orbit.Chunks.Select(c => c.Generation).ToArray();
            const float dt = 1f / 60f;
            int checkedSteps = 0;
            for (int step = 0; step < 2500; step++)
            {
                orbit.Tick(dt);
                for (int i = 0; i < 5; i++)
                {
                    var c = orbit.Chunks[i];
                    if (c.Generation == generation[i])
                    {
                        float delta = Mathf.DeltaAngle(previous[i], c.AngleDegrees);
                        Assert.AreEqual(c.AngularSpeedDegrees * dt, delta, 1e-2f, "chunk " + i + " step " + step);
                        checkedSteps++;
                    }
                    generation[i] = c.Generation;
                    previous[i] = c.AngleDegrees;
                }
            }
            Assert.Greater(checkedSteps, 5000);
        }

        [Test]
        public void Orbit_chunks_appear_and_disappear_by_scaling_without_popping()
        {
            var orbit = new RockOrbit(new Random(2), count: 6);
            var last = orbit.Chunks.Select(c => c.Scale).ToArray();
            var generation = orbit.Chunks.Select(c => c.Generation).ToArray();
            float biggest = 0f;
            bool sawZero = false;
            const float dt = 1f / 60f;
            for (int step = 0; step < 4000; step++)
            {
                orbit.Tick(dt);
                for (int i = 0; i < 6; i++)
                {
                    var c = orbit.Chunks[i];
                    Assert.AreEqual(c.Fade, c.Scale, 1e-6f, "the scale follows the smooth fade");
                    if (c.Generation == generation[i]) biggest = Mathf.Max(biggest, Mathf.Abs(c.Scale - last[i]));
                    if (c.Scale < 0.001f) sawZero = true;
                    last[i] = c.Scale;
                    generation[i] = c.Generation;
                }
            }
            Assert.IsTrue(sawZero, "chunks do disappear");
            Assert.Less(biggest, 0.03f, "no frame pops a chunk in or out");
        }

        [Test]
        public void Orbit_staggers_respawns_so_chunks_never_all_vanish_together()
        {
            for (int seed = 0; seed < 10; seed++)
            {
                var orbit = new RockOrbit(new Random(seed), count: 6);
                var generation = orbit.Chunks.Select(c => c.Generation).ToArray();
                float time = 0f, lastRespawn = -10f, minGap = float.MaxValue;
                for (int step = 0; step < 3600; step++)
                {
                    orbit.Tick(1f / 60f);
                    time += 1f / 60f;
                    Assert.IsTrue(orbit.Chunks.Any(c => c.Fade > 0.3f), "seed " + seed + " t " + time + ": something is always visible");
                    for (int i = 0; i < 6; i++)
                        if (orbit.Chunks[i].Generation != generation[i])
                        {
                            generation[i] = orbit.Chunks[i].Generation;
                            minGap = Mathf.Min(minGap, time - lastRespawn);
                            lastRespawn = time;
                        }
                }
                Assert.GreaterOrEqual(minGap, 0.04f, "seed " + seed + ": respawns are spread out");
            }
        }

        [Test]
        public void Orbit_bob_and_tumble_move_slowly_and_continuously()
        {
            var orbit = new RockOrbit(new Random(8), count: 4, bobAmplitude: 0.06f, bobHz: 0.3f, minTumbleDegrees: 20f, maxTumbleDegrees: 60f);
            var bobs = new List<float>();
            var tumble = orbit.Chunks[0].TumbleDegrees;
            var generation = orbit.Chunks[0].Generation;
            float bobLast = orbit.Chunks[0].Bob;
            const float dt = 1f / 60f;
            for (int step = 0; step < 1200; step++)
            {
                orbit.Tick(dt);
                var c = orbit.Chunks[0];
                bobs.Add(c.Bob);
                if (c.Generation == generation)
                {
                    Assert.Less(Mathf.Abs(c.Bob - bobLast), 0.003f, "gentle bob");
                    float turned = Mathf.Abs(Mathf.DeltaAngle(tumble, c.TumbleDegrees)) / dt;
                    Assert.That(turned, Is.InRange(20f - 0.1f, 60f + 0.1f), "tumble rate within the range");
                }
                generation = c.Generation;
                bobLast = c.Bob;
                tumble = c.TumbleDegrees;
            }
            Assert.Greater(bobs.Max() - bobs.Min(), 0.05f, "the bob uses most of its amplitude");
        }

        [Test]
        public void Orbit_is_deterministic_per_seed_and_new_generation_renews_the_seed()
        {
            var a = new RockOrbit(new Random(5), count: 5);
            var b = new RockOrbit(new Random(5), count: 5);
            var c = new RockOrbit(new Random(6), count: 5);
            for (int step = 0; step < 900; step++)
            {
                a.Tick(1f / 30f);
                b.Tick(1f / 30f);
                c.Tick(1f / 30f);
            }
            for (int i = 0; i < 5; i++)
            {
                Assert.AreEqual(a.Chunks[i].AngleDegrees, b.Chunks[i].AngleDegrees);
                Assert.AreEqual(a.Chunks[i].Seed, b.Chunks[i].Seed);
                Assert.AreEqual(a.Chunks[i].Generation, b.Chunks[i].Generation);
            }
            Assert.IsTrue(Enumerable.Range(0, 5).Any(i => a.Chunks[i].AngleDegrees != c.Chunks[i].AngleDegrees), "another seed behaves differently");

            var d = new RockOrbit(new Random(5), count: 3, minLifetime: 1f, maxLifetime: 1.5f);
            var seeds = new HashSet<float> { d.Chunks[0].Seed };
            for (int step = 0; step < 600; step++)
            {
                d.Tick(1f / 30f);
                seeds.Add(d.Chunks[0].Seed);
            }
            Assert.Greater(d.Chunks[0].Generation, 3);
            Assert.Greater(seeds.Count, 3, "each respawn gets a new seed");
        }

        [Test]
        public void Orbit_survives_a_hitch_and_ignores_bad_deltas()
        {
            var orbit = new RockOrbit(new Random(3), count: 5);
            orbit.Tick(float.NaN);
            orbit.Tick(-1f);
            orbit.Tick(float.PositiveInfinity);
            orbit.Tick(500f);
            foreach (var c in orbit.Chunks)
            {
                Assert.That(c.Fade, Is.InRange(0f, 1f));
                Assert.IsFalse(float.IsNaN(c.AngleDegrees));
            }
        }

        // ---- adapter ---------------------------------------------------------------------------------------------

        private RockChunks BuildAdapter(int chunks, int seed, out Renderer[] renderers)
        {
            var root = new GameObject("RockChunks");
            _made.Add(root);
            var list = new Renderer[chunks];
            for (int i = 0; i < chunks; i++)
            {
                var go = new GameObject("Chunk_" + i, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root.transform, false);
                list[i] = go.GetComponent<MeshRenderer>();
            }

            var adapter = root.AddComponent<RockChunks>();
            adapter.Configure(list, new Random(seed));
            renderers = list;
            return adapter;
        }

        private static FieldInfo Field(string name) => typeof(RockChunks).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);

        [Test]
        public void Adapter_gives_every_chunk_its_own_rock_mesh_and_places_it_on_the_orbit()
        {
            var adapter = BuildAdapter(6, 7, out var renderers);
            adapter.Step(0.5f);

            var meshes = renderers.Select(r => r.GetComponent<MeshFilter>().sharedMesh).ToArray();
            Assert.IsTrue(meshes.All(m => m != null && m.vertexCount > 0), "every chunk has a rock");
            Assert.AreEqual(6, meshes.Distinct().Count(), "each its own mesh");

            for (int i = 0; i < 6; i++)
            {
                var state = adapter.States[i];
                var p = renderers[i].transform.localPosition;
                Assert.AreEqual(state.Radius * adapter.OrbRadius, new Vector2(p.x, p.z).magnitude, 1e-3f, "orbit radius " + i);
                Assert.AreEqual((state.Height + state.Bob) * adapter.OrbRadius, p.y, 1e-3f, "height " + i);
                float angle = Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg;
                Assert.AreEqual(0f, Mathf.DeltaAngle(angle, state.AngleDegrees), 1e-2f, "angle " + i);
                Assert.AreEqual(adapter.ChunkSize * adapter.OrbRadius * state.Scale, renderers[i].transform.localScale.x, 1e-4f, "scales with the fade " + i);
                Assert.AreEqual(state.Scale > 0.001f, renderers[i].enabled, "hidden when fully faded " + i);
            }
        }

        [Test]
        public void Adapter_passes_fade_and_seed_through_a_property_block_and_keeps_the_material_shared()
        {
            var adapter = BuildAdapter(5, 3, out var renderers);
            var material = new Material(Shader.Find("Hidden/InternalErrorShader"));
            _made.Add(material);
            foreach (var r in renderers) r.sharedMaterial = material;
            adapter.Step(0.4f);

            var block = new MaterialPropertyBlock();
            for (int i = 0; i < 5; i++)
            {
                if (!renderers[i].enabled) continue;
                renderers[i].GetPropertyBlock(block);
                Assert.AreEqual(adapter.States[i].Fade, block.GetFloat("_Fade"), 1e-5f);
                Assert.AreEqual(adapter.SeedOf(i), block.GetFloat("_Seed"), 1e-5f);
                Assert.AreSame(material, renderers[i].sharedMaterial);
            }
        }

        [Test]
        public void Adapter_hide_persists_across_steps_until_show()
        {
            var adapter = BuildAdapter(5, 3, out var renderers);
            adapter.Step(0.4f);
            Assert.IsTrue(renderers.Any(r => r.enabled));

            adapter.Hide();
            Assert.IsTrue(renderers.All(r => !r.enabled));
            adapter.Step(0.2f);
            adapter.Step(0.2f);
            Assert.IsTrue(renderers.All(r => !r.enabled), "a later Step does not undo Hide");

            adapter.Show();
            adapter.Step(0.1f);
            Assert.IsTrue(renderers.Any(r => r.enabled), "Show brings them back");
        }

        [Test]
        public void Adapter_disables_the_surplus_renderers_beyond_the_maximum()
        {
            var adapter = BuildAdapter(RockOrbit.MaxChunks + 3, 2, out var renderers);
            adapter.Step(0.5f);
            for (int i = RockOrbit.MaxChunks; i < renderers.Length; i++)
                Assert.IsFalse(renderers[i].enabled, "surplus " + i);
        }

        [Test]
        public void Adapter_renews_the_seed_when_a_chunk_respawns_even_after_a_hitch()
        {
            var adapter = BuildAdapter(3, 4, out _);
            adapter.Step(0.1f);
            var seeds = Enumerable.Range(0, 3).Select(adapter.SeedOf).ToArray();
            var generations = adapter.States.Select(s => s.Generation).ToArray();
            adapter.Step(500f);
            bool renewed = false;
            for (int i = 0; i < 3; i++)
                if (adapter.States[i].Generation != generations[i]) renewed |= adapter.SeedOf(i) != seeds[i];
            Assert.IsTrue(renewed, "a respawn after a hitch gets a new seed");
        }

        [Test]
        public void Adapter_bad_serialized_values_fail_once_and_disable_the_component_instead_of_spamming()
        {
            var adapter = BuildAdapter(3, 5, out _);
            Field("minSpeedDegrees").SetValue(adapter, -5f);
            var update = typeof(RockChunks).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);

            LogAssert.Expect(LogType.Error, new Regex("RockChunks"));
            update.Invoke(adapter, null);
            update.Invoke(adapter, null);
            update.Invoke(adapter, null);

            Assert.IsFalse(adapter.enabled);
        }

        [Test]
        public void Adapter_configure_re_enables_a_component_that_a_bad_value_disabled()
        {
            var adapter = BuildAdapter(3, 5, out var renderers);
            Field("minSpeedDegrees").SetValue(adapter, -5f);
            var update = typeof(RockChunks).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);
            LogAssert.Expect(LogType.Error, new Regex("RockChunks"));
            update.Invoke(adapter, null);
            Assert.IsFalse(adapter.enabled);

            Field("minSpeedDegrees").SetValue(adapter, 20f);
            adapter.Configure(renderers, new Random(5));

            Assert.IsTrue(adapter.enabled);
            update.Invoke(adapter, null);
            Assert.IsTrue(adapter.enabled);
        }

        [Test]
        public void Adapter_destroys_the_meshes_it_generated_with_the_component()
        {
            var adapter = BuildAdapter(4, 1, out var renderers);
            adapter.Step(0.3f);
            var meshes = renderers.Select(r => r.GetComponent<MeshFilter>().sharedMesh).ToArray();
            Assert.IsTrue(meshes.All(m => m != null));

            // Not an ExecuteAlways component: OnDestroy is not called by DestroyImmediate in edit mode, so call it directly.
            typeof(RockChunks).GetMethod("OnDestroy", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(adapter, null);

            Assert.IsTrue(meshes.All(m => m == null), "generated meshes do not leak");
        }
    }
}

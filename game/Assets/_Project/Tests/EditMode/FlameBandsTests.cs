using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using HexFall.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.TestTools;
using Random = System.Random;

namespace HexFall.UI.Tests
{
    // The flame bands of the fire orb: continuous vertical strips that hug the sphere (a procedural patch of a shell
    // slightly outside it), the HexFall/FlameBand shader (fire flowing up inside the strip, dissolving into tongues at
    // the top, alpha-blended over the additive orb, PSX snap from the wind shield's shared include) and the FlameBands adapter that turns pooled
    // band renderers around the orb from the FlameCardScheduler.
    public class FlameBandsTests
    {
        private const string ShaderPath = "Assets/_Project/VFX/FireOrb/Shaders/FlameBand.shader";
        private const string MaterialPath = "Assets/_Project/VFX/FireOrb/Materials/M_FlameBand.mat";
        private const string OrbMaterialPath = "Assets/_Project/VFX/FireOrb/Materials/M_FireOrb.mat";
        private const string SharedPath = "Assets/_Project/VFX/WindShield/Shaders/WindShieldShared.hlsl";

        private readonly System.Collections.Generic.List<Object> _made = new System.Collections.Generic.List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private FlameBands Build(int bands, int seed, out Renderer[] renderers)
        {
            var root = new GameObject("FlameBands");
            _made.Add(root);
            var list = new Renderer[bands];
            for (int i = 0; i < bands; i++)
            {
                var go = new GameObject("Band_" + i, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root.transform, false);
                list[i] = go.GetComponent<MeshRenderer>();
            }
            var adapter = root.AddComponent<FlameBands>();
            adapter.Configure(list, new Random(seed));
            renderers = list;
            return adapter;
        }

        private static float AngleOf(Renderer r)
        {
            var facing = r.transform.localRotation * Vector3.right;
            return Mathf.Atan2(facing.z, facing.x) * Mathf.Rad2Deg;
        }

        // ---- mesh ------------------------------------------------------------------------------------------------

        [Test]
        public void Band_mesh_has_the_expected_vertex_and_triangle_counts()
        {
            var mesh = FlameBandMesh.Create(0.55f, 50f, 0.2f, 0.85f, 12, 10);
            _made.Add(mesh);

            Assert.AreEqual(13 * 11, mesh.vertexCount);
            Assert.AreEqual(12 * 10 * 2 * 3, mesh.triangles.Length);
        }

        [Test]
        public void Every_band_vertex_lies_on_the_shell_and_normals_point_outward()
        {
            var mesh = FlameBandMesh.Create(0.55f, 50f, 0.2f, 0.85f, 12, 10);
            _made.Add(mesh);
            var vertices = mesh.vertices;
            var normals = mesh.normals;

            for (int i = 0; i < mesh.vertexCount; i++)
            {
                Assert.AreEqual(0.55f, vertices[i].magnitude, 1e-5f, "vertex " + i);
                Assert.AreEqual(1f, Vector3.Dot(vertices[i].normalized, normals[i]), 1e-4f, "normal " + i);
            }
        }

        [Test]
        public void Band_mesh_covers_the_requested_height_range_and_arc_centred_on_plus_x()
        {
            var mesh = FlameBandMesh.Create(0.55f, 50f, 0.2f, 0.85f, 12, 10);
            _made.Add(mesh);
            var v = mesh.vertices;

            // height fraction h of the orb: y = (2h - 1) * radius, so 20 % -> -0.6 r and 85 % -> +0.7 r
            Assert.AreEqual(-0.6f * 0.55f, v.Min(p => p.y), 1e-4f);
            Assert.AreEqual(0.7f * 0.55f, v.Max(p => p.y), 1e-4f);
            var azimuth = v.Select(p => Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg).ToArray();
            Assert.AreEqual(-25f, azimuth.Min(), 1e-3f);
            Assert.AreEqual(25f, azimuth.Max(), 1e-3f);
            Assert.IsTrue(v.All(p => p.x > 0f), "centred on +X");
        }

        [Test]
        public void Band_uv_runs_across_the_arc_in_u_and_bottom_to_top_in_v()
        {
            var mesh = FlameBandMesh.Create(0.55f, 50f, 0.2f, 0.85f, 12, 10);
            _made.Add(mesh);
            var v = mesh.vertices;
            var uv = mesh.uv;

            Assert.AreEqual(0f, uv.Min(t => t.x), 1e-6f);
            Assert.AreEqual(1f, uv.Max(t => t.x), 1e-6f);
            Assert.AreEqual(0f, uv.Min(t => t.y), 1e-6f);
            Assert.AreEqual(1f, uv.Max(t => t.y), 1e-6f);

            float yMin = v.Min(p => p.y), yMax = v.Max(p => p.y);
            for (int i = 0; i < v.Length; i++)
                Assert.AreEqual((v[i].y - yMin) / (yMax - yMin), uv[i].y, 1e-4f, "V is the height 0 (bottom) to 1 (top), vertex " + i);

            // U is monotonic with the azimuth across the arc.
            var byAzimuth = Enumerable.Range(0, v.Length).OrderBy(i => Mathf.Atan2(v[i].z, v[i].x)).ToArray();
            for (int k = 1; k < byAzimuth.Length; k++)
                Assert.GreaterOrEqual(uv[byAzimuth[k]].x, uv[byAzimuth[k - 1]].x - 1e-5f);
        }

        [Test]
        public void Band_mesh_rejects_bad_arguments()
        {
            Assert.Throws<System.ArgumentException>(() => FlameBandMesh.Create(0f, 50f, 0.2f, 0.85f, 12, 10));
            Assert.Throws<System.ArgumentException>(() => FlameBandMesh.Create(float.NaN, 50f, 0.2f, 0.85f, 4, 4));
            Assert.Throws<System.ArgumentException>(() => FlameBandMesh.Create(0.5f, 0f, 0.2f, 0.85f, 12, 10));
            Assert.Throws<System.ArgumentException>(() => FlameBandMesh.Create(0.5f, 200f, 0.2f, 0.85f, 12, 10));
            Assert.Throws<System.ArgumentException>(() => FlameBandMesh.Create(0.5f, 50f, 0.8f, 0.3f, 12, 10));
            Assert.Throws<System.ArgumentException>(() => FlameBandMesh.Create(0.5f, 50f, -0.1f, 0.8f, 12, 10));
            Assert.Throws<System.ArgumentException>(() => FlameBandMesh.Create(0.5f, 50f, 0.2f, 0.85f, 0, 10));
        }

        [Test]
        public void Shared_mesh_is_cached_per_parameter_set()
        {
            var a = FlameBandMesh.GetShared(0.55f, 50f, 0.2f, 0.85f, 12, 10);
            var b = FlameBandMesh.GetShared(0.55f, 50f, 0.2f, 0.85f, 12, 10);
            var c = FlameBandMesh.GetShared(0.6f, 50f, 0.2f, 0.85f, 12, 10);

            Assert.AreSame(a, b);
            Assert.AreNotSame(a, c);
        }

        // ---- shader and material ---------------------------------------------------------------------------------

        [Test]
        public void Shader_compiles_without_errors_and_exposes_what_the_adapter_and_material_drive()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            Assert.IsNotNull(shader, ShaderPath);
            Assert.IsTrue(shader.isSupported);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
            var errors = ShaderUtil.GetShaderMessages(shader).Where(m => m.severity == ShaderCompilerMessageSeverity.Error).ToArray();
            Assert.IsEmpty(errors, string.Join("\n", errors.Select(e => e.message)));
            foreach (var name in new[] { "_CoreColor", "_MidColor", "_EdgeColor", "_Fade", "_Seed", "_RiseSpeed", "_Steps", "_SnapResolution" })
                Assert.GreaterOrEqual(shader.FindPropertyIndex(name), 0, name);
        }

        [Test]
        public void Shader_is_alpha_blended_over_the_orb_two_sided_and_reuses_the_shared_psx_snap()
        {
            var text = System.IO.File.ReadAllText(ShaderPath);
            StringAssert.Contains("Blend SrcAlpha OneMinusSrcAlpha", text, "painted over the additive orb: an additive band would vanish on its bright body");
            StringAssert.Contains("ZWrite Off", text);
            StringAssert.Contains("Cull Off", text);
            StringAssert.Contains(SharedPath, text);
            StringAssert.Contains("WindShield_Snap_float", text);
            StringAssert.DoesNotContain("float WS_Hash", text, "no duplicated noise");
            StringAssert.Contains("frac(", text, "the rise phase is wrapped to stay precise on WebGL");
            StringAssert.Contains("fmod(_Time.y", text, "time is wrapped before it is multiplied by the speed");
        }

        [Test]
        public void Material_uses_the_band_shader_with_the_same_fire_colours_as_the_orb()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            var orb = AssetDatabase.LoadAssetAtPath<Material>(OrbMaterialPath);
            Assert.IsNotNull(material, MaterialPath);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath), material.shader);
            foreach (var name in new[] { "_CoreColor", "_MidColor", "_EdgeColor" })
            {
                Color a = orb.GetColor(name), b = material.GetColor(name);
                Assert.AreEqual(a.r, b.r, 1e-3f, name + ".r");
                Assert.AreEqual(a.g, b.g, 1e-3f, name + ".g");
                Assert.AreEqual(a.b, b.b, 1e-3f, name + ".b");
            }
            Assert.GreaterOrEqual(material.GetFloat("_Steps"), 2f);
            Assert.Greater(material.GetFloat("_RiseSpeed"), 0f, "the fire flows up");
        }

        // ---- adapter ---------------------------------------------------------------------------------------------

        [Test]
        public void Bands_share_one_hugging_mesh_and_sit_on_the_orb_centre()
        {
            var adapter = Build(5, 3, out var renderers);

            adapter.Step(0.1f);

            var mesh = renderers[0].GetComponent<MeshFilter>().sharedMesh;
            Assert.IsNotNull(mesh);
            float shell = adapter.OrbRadius * adapter.ShellScale;
            Assert.Greater(shell, adapter.OrbRadius, "slightly outside the orb");
            Assert.Less(shell, adapter.OrbRadius * 1.15f, "but hugging it");
            Assert.IsTrue(mesh.vertices.All(p => Mathf.Abs(p.magnitude - shell) < 1e-4f));
            foreach (var r in renderers)
            {
                Assert.AreSame(mesh, r.GetComponent<MeshFilter>().sharedMesh, "one cached mesh");
                Assert.AreEqual(Vector3.zero, r.transform.localPosition);
                Assert.AreEqual(Vector3.one, r.transform.localScale);
            }
        }

        [Test]
        public void Bands_turn_around_the_vertical_axis_to_the_scheduler_angle()
        {
            var adapter = Build(5, 3, out var renderers);

            adapter.Step(0.1f);

            Assert.AreEqual(5, adapter.States.Count);
            for (int i = 0; i < renderers.Length; i++)
            {
                var facing = renderers[i].transform.localRotation * Vector3.right;
                Assert.AreEqual(0f, facing.y, 1e-5f, "pure Y rotation " + i);
                Assert.AreEqual(0f, Mathf.DeltaAngle(adapter.States[i].AngleDegrees, AngleOf(renderers[i])), 1e-2f, "angle " + i);
            }
        }

        [Test]
        public void Bands_follow_the_scheduler_as_time_passes()
        {
            var adapter = Build(5, 8, out var renderers);
            adapter.Step(0.01f);
            var before = renderers.Select(AngleOf).ToArray();

            adapter.Step(0.2f);

            for (int i = 0; i < renderers.Length; i++)
            {
                Assert.AreEqual(0f, Mathf.DeltaAngle(adapter.States[i].AngleDegrees, AngleOf(renderers[i])), 1e-2f);
                Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(before[i], AngleOf(renderers[i]))), 0.1f, "the band turned");
            }
        }

        [Test]
        public void A_band_is_hidden_at_fade_zero_and_shown_with_its_fade_otherwise()
        {
            var adapter = Build(5, 2, out var renderers);
            var block = new MaterialPropertyBlock();
            bool sawHidden = false, sawShown = false;

            for (int step = 0; step < 400; step++)
            {
                adapter.Step(0.02f);
                for (int i = 0; i < renderers.Length; i++)
                {
                    float fade = adapter.States[i].Fade;
                    Assert.AreEqual(fade > 0.001f, renderers[i].enabled, "band " + i + " step " + step);
                    if (!renderers[i].enabled) { sawHidden = true; continue; }
                    sawShown = true;
                    renderers[i].GetPropertyBlock(block);
                    Assert.AreEqual(fade, block.GetFloat("_Fade"), 1e-5f);
                }
            }

            Assert.IsTrue(sawHidden && sawShown);
        }

        [Test]
        public void Each_band_has_its_own_noise_seed()
        {
            var adapter = Build(5, 4, out var renderers);
            adapter.Step(0.5f);
            var block = new MaterialPropertyBlock();
            var seeds = renderers.Where(r => r.enabled).Select(r => { r.GetPropertyBlock(block); return block.GetFloat("_Seed"); }).ToArray();

            Assert.Greater(seeds.Length, 1);
            Assert.AreEqual(seeds.Length, seeds.Distinct().Count());
        }

        [Test]
        public void A_respawned_band_gets_a_new_seed_even_after_a_big_hitch()
        {
            var adapter = Build(5, 12, out _);
            adapter.Step(0.016f);
            var seeds = Enumerable.Range(0, 5).Select(adapter.SeedOf).ToArray();
            var generations = adapter.States.Select(s => s.Generation).ToArray();

            adapter.Step(50f); // every band respawned

            for (int i = 0; i < 5; i++)
            {
                Assert.Greater(adapter.States[i].Generation, generations[i], "respawned " + i);
                Assert.AreNotEqual(seeds[i], adapter.SeedOf(i), "new seed " + i);
            }
        }

        [Test]
        public void Same_random_gives_the_same_layout()
        {
            var a = Build(5, 6, out var ra);
            var b = Build(5, 6, out var rb);
            a.Step(0.3f);
            b.Step(0.3f);

            for (int i = 0; i < ra.Length; i++)
                Assert.AreEqual(ra[i].transform.localRotation, rb[i].transform.localRotation);
        }

        [Test]
        public void Hide_disables_every_band_and_stays_hidden_across_later_steps_until_shown()
        {
            var adapter = Build(4, 1, out var renderers);
            adapter.Step(0.3f);
            Assert.IsTrue(renderers.Any(r => r.enabled), "some band is visible before hiding");

            adapter.Hide();
            Assert.IsTrue(renderers.All(r => !r.enabled));
            for (int i = 0; i < 100; i++) adapter.Step(0.05f);
            Assert.IsTrue(renderers.All(r => !r.enabled), "Step must not undo Hide");

            adapter.Show();
            adapter.Step(0.05f);
            Assert.IsTrue(renderers.Any(r => r.enabled), "Show lets the bands fade in again");
        }

        [Test]
        public void Null_slots_are_skipped()
        {
            var adapter = Build(4, 1, out var renderers);
            adapter.Step(0.3f);
            Object.DestroyImmediate(renderers[1].gameObject);

            Assert.DoesNotThrow(() => adapter.Step(0.1f));
            Assert.DoesNotThrow(() => adapter.Hide());
        }

        [Test]
        public void More_renderers_than_the_maximum_leave_the_surplus_disabled()
        {
            var adapter = Build(FlameCardScheduler.MaxCards + 2, 7, out var renderers);
            foreach (var r in renderers) r.enabled = true;

            for (int i = 0; i < 20; i++) adapter.Step(0.1f);

            Assert.AreEqual(FlameCardScheduler.MaxCards, adapter.States.Count);
            Assert.IsFalse(renderers[FlameCardScheduler.MaxCards].enabled);
            Assert.IsFalse(renderers[FlameCardScheduler.MaxCards + 1].enabled);
        }

        [Test]
        public void Bad_serialized_values_fail_once_and_disable_the_component_instead_of_spamming()
        {
            var adapter = Build(3, 5, out _);
            typeof(FlameBands).GetField("angularSpeedDegrees", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(adapter, -5f);
            var update = typeof(FlameBands).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);

            LogAssert.Expect(LogType.Error, new Regex("FlameBands"));
            update.Invoke(adapter, null);
            update.Invoke(adapter, null);
            update.Invoke(adapter, null);

            Assert.IsFalse(adapter.enabled);
        }

        [Test]
        public void Configure_re_enables_a_component_that_a_bad_value_disabled()
        {
            var adapter = Build(3, 5, out var renderers);
            var angular = typeof(FlameBands).GetField("angularSpeedDegrees", BindingFlags.NonPublic | BindingFlags.Instance);
            angular.SetValue(adapter, -5f);
            var update = typeof(FlameBands).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);
            LogAssert.Expect(LogType.Error, new Regex("FlameBands"));
            update.Invoke(adapter, null);
            Assert.IsFalse(adapter.enabled);

            angular.SetValue(adapter, 70f);
            adapter.Configure(renderers, new Random(5));

            Assert.IsTrue(adapter.enabled, "a fixed configuration brings the bands back");
            update.Invoke(adapter, null);
            Assert.IsTrue(adapter.enabled, "and Update runs again without failing");
        }

        [Test]
        public void Clearing_the_shared_meshes_destroys_them_so_a_domain_reload_does_not_leak_them()
        {
            var a = FlameBandMesh.GetShared(0.77f, 50f, 0.2f, 0.85f, 6, 5);
            Assert.IsTrue(a != null);

            FlameBandMesh.ClearShared();

            Assert.IsTrue(a == null, "the cached mesh was destroyed");
            var b = FlameBandMesh.GetShared(0.77f, 50f, 0.2f, 0.85f, 6, 5);
            Assert.IsTrue(b != null, "and the cache builds a fresh one on demand");
            Assert.AreNotSame(a, b);
            FlameBandMesh.ClearShared();
        }

        [Test]
        public void Stepping_without_bands_is_an_error_and_bad_deltas_change_nothing()
        {
            var empty = new GameObject("empty");
            _made.Add(empty);
            Assert.Throws<System.InvalidOperationException>(() => empty.AddComponent<FlameBands>().Step(0.1f));

            var adapter = Build(5, 5, out var renderers);
            adapter.Step(0.1f);
            var before = renderers.Select(r => r.transform.localRotation).ToArray();
            adapter.Step(-1f);
            adapter.Step(float.NaN);
            CollectionAssert.AreEqual(before, renderers.Select(r => r.transform.localRotation).ToArray());
        }
    }
}

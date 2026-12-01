using System.Linq;
using HexFall.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using Random = System.Random;

namespace HexFall.UI.Tests
{
    // The flame cards of the fire orb: the HexFall/FlameCard shader (a flame tongue cut by noise, additive, PSX
    // snap from the wind shield's shared include) and the FlameCards adapter that places pooled quads from the
    // FlameCardScheduler: tangent to the sphere (facing outward), orbiting horizontally.
    public class FlameCardsTests
    {
        private const string ShaderPath = "Assets/_Project/VFX/FireOrb/Shaders/FlameCard.shader";
        private const string MaterialPath = "Assets/_Project/VFX/FireOrb/Materials/M_FlameCard.mat";
        private const string SharedPath = "Assets/_Project/VFX/WindShield/Shaders/WindShieldShared.hlsl";

        private readonly System.Collections.Generic.List<Object> _made = new System.Collections.Generic.List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private static float Wrap(float degrees)
        {
            degrees %= 360f;
            return degrees < 0f ? degrees + 360f : degrees;
        }

        private FlameCards Build(int cards, int seed, out Renderer[] renderers)
        {
            var root = new GameObject("FlameCards");
            _made.Add(root);
            var list = new Renderer[cards];
            for (int i = 0; i < cards; i++)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(quad.GetComponent<Collider>());
                quad.transform.SetParent(root.transform, false);
                list[i] = quad.GetComponent<Renderer>();
            }
            var adapter = root.AddComponent<FlameCards>();
            adapter.Configure(list, new Random(seed));
            renderers = list;
            return adapter;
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
            foreach (var name in new[] { "_HotColor", "_TipColor", "_Fade", "_Seed", "_RiseSpeed", "_Steps", "_SnapResolution" })
                Assert.GreaterOrEqual(shader.FindPropertyIndex(name), 0, name);
        }

        [Test]
        public void Shader_is_additive_two_sided_and_reuses_the_shared_psx_snap()
        {
            var text = System.IO.File.ReadAllText(ShaderPath);
            StringAssert.Contains("Blend SrcAlpha One", text);
            StringAssert.Contains("ZWrite Off", text);
            StringAssert.Contains("Cull Off", text);
            StringAssert.Contains(SharedPath, text);
            StringAssert.Contains("WindShield_Snap_float", text);
            StringAssert.DoesNotContain("float WS_Hash", text, "no duplicated noise");
            StringAssert.Contains("frac(", text, "the rise phase is wrapped to stay precise on WebGL");
        }

        [Test]
        public void Material_uses_the_shader_with_a_hot_base_and_a_red_tip()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(material, MaterialPath);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath), material.shader);
            var hot = material.GetColor("_HotColor");
            var tip = material.GetColor("_TipColor");
            Assert.Greater(hot.g, tip.g, "the base is yellower than the tip");
            Assert.Greater(tip.r, tip.g, "the tip is red");
            Assert.GreaterOrEqual(material.GetFloat("_Steps"), 2f);
        }

        // ---- adapter ---------------------------------------------------------------------------------------------

        [Test]
        public void Cards_are_placed_on_the_scheduler_orbit_facing_outward()
        {
            var adapter = Build(5, 3, out var renderers);

            adapter.Step(0.1f);

            Assert.AreEqual(5, adapter.States.Count);
            float orbRadius = adapter.OrbRadius;
            for (int i = 0; i < renderers.Length; i++)
            {
                var s = adapter.States[i];
                var p = renderers[i].transform.localPosition;
                Assert.AreEqual(s.Radius * orbRadius, new Vector2(p.x, p.z).magnitude, 1e-4f, "radius " + i);
                Assert.AreEqual(0f, Mathf.DeltaAngle(s.AngleDegrees, Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg), 1e-2f, "angle " + i);
                Assert.AreEqual(s.Height * orbRadius + adapter.CardSize.y * 0.5f, p.y, 1e-4f, "height " + i);
                var radial = new Vector3(p.x, 0f, p.z).normalized;
                Assert.AreEqual(1f, Vector3.Dot(renderers[i].transform.forward, radial), 1e-4f, "outward " + i);
                Assert.AreEqual(adapter.CardSize.x, renderers[i].transform.localScale.x, 1e-5f);
                Assert.AreEqual(adapter.CardSize.y, renderers[i].transform.localScale.y, 1e-5f);
            }
        }

        [Test]
        public void Cards_follow_the_scheduler_as_time_passes()
        {
            var adapter = Build(5, 8, out var renderers);
            adapter.Step(0.01f);
            var angles = renderers.Select(r => Mathf.Atan2(r.transform.localPosition.z, r.transform.localPosition.x) * Mathf.Rad2Deg).ToArray();

            adapter.Step(0.2f);

            for (int i = 0; i < renderers.Length; i++)
            {
                var p = renderers[i].transform.localPosition;
                float now = Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg;
                Assert.AreEqual(Wrap(adapter.States[i].AngleDegrees), Wrap(now), 1e-2f);
                Assert.AreNotEqual(angles[i], now, "the card moved");
            }
        }

        [Test]
        public void A_card_is_hidden_at_fade_zero_and_shown_with_its_fade_otherwise()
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
                    Assert.AreEqual(fade > 0.001f, renderers[i].enabled, "card " + i + " step " + step);
                    if (!renderers[i].enabled) { sawHidden = true; continue; }
                    sawShown = true;
                    renderers[i].GetPropertyBlock(block);
                    Assert.AreEqual(fade, block.GetFloat("_Fade"), 1e-5f);
                }
            }

            Assert.IsTrue(sawHidden && sawShown);
        }

        [Test]
        public void Each_card_has_its_own_noise_seed()
        {
            var adapter = Build(5, 4, out var renderers);
            adapter.Step(0.5f);
            var block = new MaterialPropertyBlock();
            var seeds = renderers.Where(r => r.enabled).Select(r => { r.GetPropertyBlock(block); return block.GetFloat("_Seed"); }).ToArray();

            Assert.Greater(seeds.Length, 1);
            Assert.AreEqual(seeds.Length, seeds.Distinct().Count());
        }

        [Test]
        public void Same_random_gives_the_same_layout()
        {
            var a = Build(5, 6, out var ra);
            var b = Build(5, 6, out var rb);
            a.Step(0.3f);
            b.Step(0.3f);

            for (int i = 0; i < ra.Length; i++)
                Assert.AreEqual(ra[i].transform.localPosition, rb[i].transform.localPosition);
        }

        [Test]
        public void Hide_disables_every_card_and_null_slots_are_skipped()
        {
            var adapter = Build(4, 1, out var renderers);
            adapter.Step(0.3f);
            Object.DestroyImmediate(renderers[1].gameObject);

            Assert.DoesNotThrow(() => adapter.Step(0.1f));
            adapter.Hide();

            Assert.IsTrue(renderers.Where(r => r != null).All(r => !r.enabled));
        }

        [Test]
        public void Stepping_without_cards_is_an_error_and_bad_deltas_change_nothing()
        {
            var empty = new GameObject("empty");
            _made.Add(empty);
            Assert.Throws<System.InvalidOperationException>(() => empty.AddComponent<FlameCards>().Step(0.1f));

            var adapter = Build(5, 5, out var renderers);
            adapter.Step(0.1f);
            var before = renderers.Select(r => r.transform.localPosition).ToArray();
            adapter.Step(-1f);
            adapter.Step(float.NaN);
            CollectionAssert.AreEqual(before, renderers.Select(r => r.transform.localPosition).ToArray());
        }
    }
}

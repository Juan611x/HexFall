using System.Reflection;
using HexFall.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace HexFall.UI.Tests
{
    // The ink vignette on the local player's HUD: a hit that got through darkens the screen edges (more for a
    // bigger hit, on the side it came from), the ink fades out and the image is hidden while nothing shows.
    public class DamageVignetteHudTests
    {
        private const string HudPrefab = "Assets/_Project/Prefabs/UI/Hud.prefab";
        private const string ShaderName = "HexFall/UI/DamageVignette";
        private const string MaterialPath = "Assets/_Project/VFX/DamageIndicator/Materials/M_DamageVignette.mat";
        private static readonly Vector3 Viewer = new Vector3(1f, 1.7f, 2f);
        private GameObject _go;
        private DamageVignetteHud _hud;

        private void Invoke(string method) =>
            typeof(DamageVignetteHud).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_hud, null);

        private void Set(string field, object value) =>
            typeof(DamageVignetteHud).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_hud, value);

        private object Get(string field) =>
            typeof(DamageVignetteHud).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_hud);

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("Vignette", typeof(RectTransform));
            _hud = _go.AddComponent<DamageVignetteHud>();
            var shader = Shader.Find(ShaderName);
            if (shader != null) Set("vignetteMaterial", new Material(shader));
        }

        [TearDown]
        public void TearDown()
        {
            Invoke("OnDisable");
            var material = Get("vignetteMaterial") as Material;
            if (material != null && !AssetDatabase.Contains(material)) Object.DestroyImmediate(material);
            Object.DestroyImmediate(_go);
        }

        private void Enable() => Invoke("OnEnable");

        private static void Hit(int taken, Vector3 origin, int max = 100) =>
            LocalDamageFeed.Report(new LocalDamage(taken, ParryGrade.None, origin, max));

        private float Shown(string property) => _hud.Graphic.material.GetFloat(property);

        // --- Behaviour ---

        [Test]
        public void Nothing_shows_until_the_local_player_is_hit()
        {
            Enable();
            _hud.Tick(0f, Viewer, Vector3.forward);

            Assert.AreEqual(0f, _hud.Intensity, 0f);
            Assert.IsFalse(_hud.Graphic.enabled);
            Assert.IsFalse(_hud.Graphic.raycastTarget);
        }

        [Test]
        public void A_hit_that_gets_through_shows_the_ink()
        {
            Enable();
            _hud.Tick(0f, Viewer, Vector3.forward);

            Hit(30, Viewer + Vector3.forward * 10f);
            _hud.Tick(0f, Viewer, Vector3.forward);

            Assert.Greater(_hud.Intensity, 0f);
            Assert.IsTrue(_hud.Graphic.enabled);
            Assert.AreEqual(_hud.Intensity, Shown("_Intensity"), 0.0001f);
        }

        [Test]
        public void A_bigger_hit_pushes_the_ink_further()
        {
            Enable();
            Hit(10, Viewer + Vector3.forward * 10f);
            _hud.Tick(0f, Viewer, Vector3.forward);
            var scratch = _hud.Intensity;
            Invoke("OnDisable");
            Enable();

            Hit(90, Viewer + Vector3.forward * 10f);
            _hud.Tick(0f, Viewer, Vector3.forward);

            Assert.Greater(_hud.Intensity, scratch);
        }

        [Test]
        public void A_fully_absorbed_hit_shows_nothing()
        {
            Enable();

            Hit(0, Viewer + Vector3.forward * 10f);
            _hud.Tick(0f, Viewer, Vector3.forward);

            Assert.AreEqual(0f, _hud.Intensity, 0f);
            Assert.IsFalse(_hud.Graphic.enabled);
        }

        [Test]
        public void The_ink_fades_and_the_image_is_hidden_again_after_the_lifetime()
        {
            Set("lifetimeSeconds", 1f);
            Enable();
            Hit(100, Viewer + Vector3.forward * 10f);
            _hud.Tick(0f, Viewer, Vector3.forward);
            var fresh = _hud.Intensity;

            _hud.Tick(0.5f, Viewer, Vector3.forward);
            var later = _hud.Intensity;
            _hud.Tick(0.6f, Viewer, Vector3.forward);

            Assert.Greater(fresh, later);
            Assert.AreEqual(0f, _hud.Intensity, 0f);
            Assert.IsFalse(_hud.Graphic.enabled, "no image to draw while idle");
        }

        [Test]
        public void Hits_stack_up_to_full_ink()
        {
            Enable();

            Hit(100, Viewer + Vector3.forward * 10f);
            Hit(100, Viewer + Vector3.forward * 10f);
            _hud.Tick(0f, Viewer, Vector3.forward);

            Assert.AreEqual(1f, _hud.Intensity, 0.0001f);
        }

        [Test]
        public void The_ink_favours_the_edge_facing_the_hit_and_follows_the_camera_turn_at_the_hit()
        {
            Enable();
            _hud.Tick(0f, Viewer, Vector3.forward);

            Hit(30, Viewer + new Vector3(10f, 0f, 0f));
            _hud.Tick(0f, Viewer, Vector3.forward);

            Assert.AreEqual(90f, Shown("_DirAngle"), 0.01f, "right of the viewer");
        }

        [Test]
        public void The_directional_weight_and_the_look_settings_reach_the_material()
        {
            Set("directionalWeight", 0.25f);
            Set("noiseScale", 7f);
            Set("edgeSoftness", 0.2f);
            Set("inkColor", new Color(0.1f, 0.2f, 0.3f, 1f));
            Set("glowColor", new Color(0.9f, 0.8f, 0.7f, 1f));
            Enable();

            var material = _hud.Graphic.material;

            Assert.AreEqual(0.25f, material.GetFloat("_DirWeight"), 0.0001f);
            Assert.AreEqual(7f, material.GetFloat("_NoiseScale"), 0.0001f);
            Assert.AreEqual(0.2f, material.GetFloat("_EdgeSoftness"), 0.0001f);
            Assert.AreEqual(0.1f, material.GetColor("_Color").r, 0.0001f);
            Assert.AreEqual(0.9f, material.GetColor("_GlowColor").r, 0.0001f);
        }

        [Test]
        public void Each_vignette_works_on_its_own_copy_of_the_material()
        {
            Enable();
            var shared = (Material)Get("vignetteMaterial");

            Assert.AreNotSame(shared, _hud.Graphic.material);
        }

        [Test]
        public void A_disabled_vignette_stops_listening()
        {
            Enable();
            Invoke("OnDisable");

            Hit(30, Viewer + Vector3.forward * 10f);
            Invoke("OnEnable");
            _hud.Tick(0f, Viewer, Vector3.forward);

            Assert.AreEqual(0f, _hud.Intensity, 0f);
        }

        [Test]
        public void Disabling_clears_the_ink()
        {
            Enable();
            Hit(100, Viewer + Vector3.forward * 10f);
            _hud.Tick(0f, Viewer, Vector3.forward);

            Invoke("OnDisable");
            Invoke("OnEnable");
            _hud.Tick(0f, Viewer, Vector3.forward);

            Assert.AreEqual(0f, _hud.Intensity, 0f);
        }

        [Test]
        public void By_default_the_ink_is_dark_red_and_fades_in_about_half_a_second()
        {
            Assert.AreEqual(0.6f, (float)Get("lifetimeSeconds"), 0.001f);
            Assert.AreEqual(0.35f, (float)Get("minStrength"), 0.001f);
            Assert.AreEqual(1f, (float)Get("maxStrength"), 0.001f);
            var ink = (Color)Get("inkColor");
            Assert.Greater(ink.r, ink.g);
            Assert.Greater(ink.r, ink.b);
            Assert.Less(ink.r, 0.5f, "dark");
        }

        // --- Shader and material ---

        [Test]
        public void The_shader_exists_and_has_the_ink_properties()
        {
            var shader = Shader.Find(ShaderName);

            Assert.IsNotNull(shader, ShaderName);
            Assert.IsTrue(shader.isSupported);
            foreach (var name in new[] { "_Intensity", "_DirAngle", "_DirWeight", "_Color", "_GlowColor", "_NoiseScale", "_EdgeSoftness", "_Opacity" })
                Assert.GreaterOrEqual(shader.FindPropertyIndex(name), 0, name);
        }

        [Test]
        public void The_material_uses_the_vignette_shader()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);

            Assert.IsNotNull(material);
            Assert.AreEqual(ShaderName, material.shader.name);
            Assert.AreEqual(0f, material.GetFloat("_Intensity"), 0f, "idle by default");
            Assert.AreEqual(0.45f, material.GetFloat("_Opacity"), 0.001f);
        }

        private static Texture2D Render(float intensity, float dirWeight = 0f, float dirAngle = 0f, float opacity = -1f)
        {
            var material = new Material(Shader.Find(ShaderName));
            if (opacity >= 0f) material.SetFloat("_Opacity", opacity);
            material.SetFloat("_Intensity", intensity);
            material.SetFloat("_DirWeight", dirWeight);
            material.SetFloat("_DirAngle", dirAngle);
            material.SetFloat("_Aspect", 16f / 9f);
            var rt = RenderTexture.GetTemporary(160, 90, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, Color.clear);
            Graphics.Blit(null, rt, material);
            var texture = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false, true);
            texture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(material);
            return texture;
        }

        private static float MaxAlpha(Texture2D texture)
        {
            var max = 0f;
            foreach (var pixel in texture.GetPixels()) max = Mathf.Max(max, pixel.a);
            return max;
        }

        [Test]
        public void At_zero_intensity_the_shader_draws_nothing()
        {
            var texture = Render(0f);

            Assert.AreEqual(0f, MaxAlpha(texture), 0f);
            Object.DestroyImmediate(texture);
        }

        [Test]
        public void At_full_intensity_the_default_opacity_keeps_the_ink_see_through_but_noticeable()
        {
            var texture = Render(1f, 0f, 0f, 0.5f);

            var max = MaxAlpha(texture);
            var corner = texture.GetPixel(2, 2).a;
            var side = texture.GetPixel(1, 45).a;
            Object.DestroyImmediate(texture);

            Assert.LessOrEqual(max, 0.55f, "not the protagonist");
            Assert.Greater(corner, 0.2f);
            Assert.Greater(side, 0.2f);
        }

        [Test]
        public void Zero_opacity_draws_nothing_even_at_full_intensity()
        {
            var texture = Render(1f, 0f, 0f, 0f);

            Assert.AreEqual(0f, MaxAlpha(texture), 0f);
            Object.DestroyImmediate(texture);
        }

        [Test]
        public void The_opacity_default_reaches_the_material()
        {
            Assert.AreEqual(0.45f, (float)Get("opacity"), 0.001f);
            Set("opacity", 0.3f);
            Enable();

            Assert.AreEqual(0.3f, Shown("_Opacity"), 0.0001f);
        }

        [Test]
        public void With_ink_the_edges_are_dark_and_the_centre_stays_clear()
        {
            var texture = Render(0.8f);

            var centre = texture.GetPixel(80, 45).a;
            var corner = texture.GetPixel(2, 2).a;
            var side = texture.GetPixel(1, 45).a;
            Object.DestroyImmediate(texture);

            Assert.AreEqual(0f, centre, 0.001f, "the middle of the screen is never inked");
            Assert.Greater(corner, 0.15f, "half the old 0.3 threshold: the default opacity is 0.45");
            Assert.Greater(side, 0.15f);
        }

        [Test]
        public void More_intensity_covers_more_of_the_screen()
        {
            var low = Render(0.3f);
            var high = Render(1f);
            var lowSum = 0f;
            var highSum = 0f;
            foreach (var pixel in low.GetPixels()) lowSum += pixel.a;
            foreach (var pixel in high.GetPixels()) highSum += pixel.a;
            Object.DestroyImmediate(low);
            Object.DestroyImmediate(high);

            Assert.Greater(highSum, lowSum);
        }

        [Test]
        public void The_directional_weight_inks_the_hit_side_more()
        {
            var texture = Render(0.5f, 1f, 90f);
            var hitSide = 0f;
            var otherSide = 0f;
            for (var y = 0; y < texture.height; y++)
                for (var x = 0; x < texture.width; x++)
                {
                    if (x > texture.width * 3 / 4) hitSide += texture.GetPixel(x, y).a;
                    if (x < texture.width / 4) otherSide += texture.GetPixel(x, y).a;
                }
            Object.DestroyImmediate(texture);

            Assert.Greater(hitSide, otherSide, "a hit from the right inks the right edge more");
        }

        [TestCase(0f, 80, 54, 80, 88)]
        [TestCase(90f, 96, 45, 158, 45)]
        [TestCase(180f, 80, 36, 80, 1)]
        [TestCase(270f, 64, 45, 1, 45)]
        public void A_strong_directional_hit_never_inks_the_centre_but_still_inks_the_hit_edge(
            float angle, int nearX, int nearY, int edgeX, int edgeY)
        {
            var texture = Render(1f, 1f, angle, 1f);

            var centre = texture.GetPixel(80, 45).a;
            var near = texture.GetPixel(nearX, nearY).a;
            var edge = texture.GetPixel(edgeX, edgeY).a;
            Object.DestroyImmediate(texture);

            Assert.AreEqual(0f, centre, 0f, "centre");
            Assert.AreEqual(0f, near, 0f, "a bit off-centre toward the hit");
            Assert.Greater(edge, 0.3f, "the hit-side edge keeps its ink");
        }

        // --- Missing material ---

        [Test]
        public void Without_a_material_the_vignette_stays_hidden_and_a_hit_does_not_throw()
        {
            Set("vignetteMaterial", null);
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("DamageVignetteHud"));
            Enable();

            Assert.DoesNotThrow(() =>
            {
                Hit(100, Viewer + Vector3.forward * 10f);
                _hud.Tick(0f, Viewer, Vector3.forward);
                _hud.Tick(0.1f, Viewer, Vector3.forward);
            });

            Assert.IsFalse(_hud.Graphic.enabled, "no material: never draw the default white quad");
        }

        // --- Prefab ---

        [Test]
        public void The_hud_prefab_carries_the_vignette_below_the_marks_on_the_indicator_canvas()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefab);

            var hud = prefab.GetComponentInChildren<DamageVignetteHud>(true);

            Assert.IsNotNull(hud, "the vignette is on the HUD prefab");
            var indicator = prefab.GetComponentInChildren<DamageIndicatorHud>(true);
            Assert.AreSame(indicator.transform, hud.transform.parent, "a child of the indicator canvas");
            Assert.IsNotNull(indicator.GetComponent<Canvas>());
            Assert.AreEqual(0, hud.transform.GetSiblingIndex(), "drawn before (below) the marks");
            var image = hud.GetComponent<RawImage>();
            Assert.IsNotNull(image);
            Assert.IsFalse(image.raycastTarget, "it must not catch clicks");
            var rect = (RectTransform)hud.transform;
            Assert.AreEqual(Vector2.zero, rect.anchorMin);
            Assert.AreEqual(Vector2.one, rect.anchorMax);
            Assert.AreEqual(Vector2.zero, rect.sizeDelta, "it covers the whole screen");
            var serialized = new SerializedObject(hud);
            var material = serialized.FindProperty("vignetteMaterial").objectReferenceValue as Material;
            Assert.IsNotNull(material, "vignette material");
            Assert.AreEqual(ShaderName, material.shader.name);
            Assert.AreEqual(0.6f, serialized.FindProperty("lifetimeSeconds").floatValue, 0.001f);
            Assert.AreEqual(0.45f, serialized.FindProperty("opacity").floatValue, 0.001f);
        }
    }
}

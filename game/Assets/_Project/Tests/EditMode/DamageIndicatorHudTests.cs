using System.Reflection;
using HexFall.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace HexFall.UI.Tests
{
    // The local player's directional damage indicator on the HUD: a hit that got through puts a mark on the arc
    // pointing at the attacker, it turns with the camera and fades out, and the radius is a setting that moves
    // the pieces without touching the line thickness.
    public class DamageIndicatorHudTests
    {
        private const string HudPrefab = "Assets/_Project/Prefabs/UI/Hud.prefab";
        private static readonly Vector3 Viewer = new Vector3(1f, 1.7f, 2f);
        private GameObject _go;
        private DamageIndicatorHud _hud;

        private void Invoke(string method) =>
            typeof(DamageIndicatorHud).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_hud, null);

        private void Set(string field, object value) =>
            typeof(DamageIndicatorHud).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_hud, value);

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("DamageIndicator", typeof(RectTransform));
            _hud = _go.AddComponent<DamageIndicatorHud>();
        }

        [TearDown]
        public void TearDown()
        {
            Invoke("OnDisable");
            Object.DestroyImmediate(_go);
        }

        private void Enable() => Invoke("OnEnable");

        private static void Hit(int taken, Vector3 origin) => LocalDamageFeed.Report(new LocalDamage(taken, ParryGrade.None, origin, 100));

        [Test]
        public void A_hit_that_gets_through_shows_one_mark_pointing_at_the_attacker()
        {
            Enable();

            Hit(30, Viewer + new Vector3(10f, 0f, 0f));
            _hud.Tick(0f, Viewer, Vector3.forward);

            Assert.AreEqual(1, _hud.ActiveMarks);
            Assert.AreEqual(-90f, Mathf.DeltaAngle(0f, _hud.Slots[0].Root.localEulerAngles.z), 0.01f, "right of the viewer, clockwise on screen");
            Assert.IsTrue(_hud.Slots[0].Root.gameObject.activeSelf);
        }

        [Test]
        public void A_fully_absorbed_hit_shows_nothing()
        {
            Enable();

            Hit(0, Viewer + Vector3.forward * 10f);
            _hud.Tick(0f, Viewer, Vector3.forward);

            Assert.AreEqual(0, _hud.ActiveMarks);
        }

        [Test]
        public void The_mark_turns_with_the_camera()
        {
            Enable();
            Hit(30, Viewer + Vector3.forward * 10f);
            _hud.Tick(0f, Viewer, Vector3.forward);
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, _hud.Slots[0].Root.localEulerAngles.z), 0.01f);

            _hud.Tick(0.1f, Viewer, Vector3.right);

            Assert.AreEqual(90f, Mathf.DeltaAngle(0f, _hud.Slots[0].Root.localEulerAngles.z), 0.01f, "the attacker is now on the left");
        }

        [Test]
        public void The_mark_fades_and_goes_away_after_its_lifetime()
        {
            Set("lifetimeSeconds", 1f);
            Enable();
            Hit(100, Viewer + Vector3.forward * 10f);
            _hud.Tick(0f, Viewer, Vector3.forward);
            var fresh = _hud.Slots[0].Tip.color.a;

            _hud.Tick(0.5f, Viewer, Vector3.forward);
            var later = _hud.Slots[0].Tip.color.a;
            _hud.Tick(0.6f, Viewer, Vector3.forward);

            Assert.Greater(fresh, later);
            Assert.AreEqual(0, _hud.ActiveMarks);
            Assert.IsFalse(_hud.Slots[0].Root.gameObject.activeSelf);
        }

        [Test]
        public void A_second_hit_from_the_same_place_refreshes_the_mark_instead_of_stacking()
        {
            Enable();

            Hit(20, Viewer + Vector3.forward * 10f);
            Hit(20, Viewer + Vector3.forward * 10.5f);
            _hud.Tick(0f, Viewer, Vector3.forward);

            Assert.AreEqual(1, _hud.ActiveMarks);
        }

        [Test]
        public void A_disabled_indicator_stops_listening()
        {
            Enable();
            Invoke("OnDisable");

            Hit(30, Viewer + Vector3.forward * 10f);
            Invoke("OnEnable");
            _hud.Tick(0f, Viewer, Vector3.forward);

            Assert.AreEqual(0, _hud.ActiveMarks);
        }

        [Test]
        public void The_tip_and_runes_sit_at_the_radius_and_the_arc_grows_with_it()
        {
            Set("radius", 280f);
            Enable();
            var slot = _hud.Slots[0];
            Assert.AreEqual(280f, slot.Tip.rectTransform.anchoredPosition.y, 0.01f);
            var arcSmall = slot.Arc.rectTransform.sizeDelta.x;

            Set("radius", 400f);
            _hud.Layout();

            Assert.AreEqual(400f, slot.Tip.rectTransform.anchoredPosition.y, 0.01f);
            Assert.Greater(slot.Arc.rectTransform.sizeDelta.x, arcSmall);
            foreach (var rune in slot.Runes) Assert.Greater(rune.rectTransform.anchoredPosition.magnitude, 400f, "runes are outside the line");
        }

        [Test]
        public void The_radius_does_not_change_the_line_thickness_or_the_rune_size()
        {
            Set("radius", 280f);
            Set("thickness", 4f);
            Enable();
            var slot = _hud.Slots[0];
            var thickness = slot.Arc.material.GetFloat("_Thickness");
            var runeSize = slot.Runes[0].rectTransform.sizeDelta;

            Set("radius", 500f);
            _hud.Layout();

            Assert.AreEqual(4f, thickness, 0.001f);
            Assert.AreEqual(thickness, slot.Arc.material.GetFloat("_Thickness"), 0.001f);
            Assert.AreEqual(500f, slot.Arc.material.GetFloat("_Radius"), 0.001f);
            Assert.AreEqual(runeSize, slot.Runes[0].rectTransform.sizeDelta);
        }

        [Test]
        public void Runes_are_bigger_near_the_tip_than_at_the_ends()
        {
            Enable();
            var runes = _hud.Slots[0].Runes;

            var nearTip = runes[runes.Count / 2 - 1].rectTransform.sizeDelta.x;
            var atEnd = runes[0].rectTransform.sizeDelta.x;

            Assert.Greater(nearTip, atEnd);
        }

        private object Get(string field) =>
            typeof(DamageIndicatorHud).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_hud);

        [Test]
        public void By_default_the_arc_is_halfway_to_the_screen_edge_and_runes_keep_off_the_thorn()
        {
            Assert.AreEqual(180f, (float)Get("radius"), 0.001f);
            Assert.AreEqual(0.20f, (float)Get("tipGap"), 0.001f);
            Assert.AreEqual(30f, (float)Get("thornHeight"), 0.001f);
            Assert.AreEqual(28f, (float)Get("thornHalfWidth"), 0.001f);
            Assert.AreEqual(26, (int)Get("runeCount"));
            Assert.AreEqual(0.875f, (float)Get("tipScale"), 0.001f);
        }

        [Test]
        public void By_default_the_runes_stay_clear_of_the_thorn_and_of_each_other()
        {
            Enable();
            var slot = _hud.Slots[0];
            var thornAngle = (float)Get("thornHalfWidth") / (float)Get("radius") * Mathf.Rad2Deg;

            for (var i = 0; i < slot.Runes.Count; i++)
            {
                var glyph = slot.Runes[i].rectTransform.sizeDelta.x * (40f / 96f);
                var distance = slot.Runes[i].rectTransform.anchoredPosition.magnitude;
                var halfGlyphAngle = glyph * 0.5f / distance * Mathf.Rad2Deg;
                Assert.Greater(Mathf.Abs(slot.RuneOffsets[i]) - halfGlyphAngle, thornAngle, "rune " + i + " touches the thorn");
                if (i == 0 || Mathf.Sign(slot.RuneOffsets[i]) != Mathf.Sign(slot.RuneOffsets[i - 1])) continue;
                var gap = (slot.Runes[i].rectTransform.anchoredPosition - slot.Runes[i - 1].rectTransform.anchoredPosition).magnitude;
                var previous = slot.Runes[i - 1].rectTransform.sizeDelta.x * (40f / 96f);
                Assert.Greater(gap, 0.5f * Mathf.Max(glyph, previous), "runes " + (i - 1) + " and " + i + " overlap");
            }
        }

        [Test]
        public void The_thorn_is_in_canvas_units_so_the_radius_does_not_change_its_shape()
        {
            Set("thornHeight", 48f);
            Set("thornHalfWidth", 45f);
            Set("radius", 180f);
            Enable();
            var material = _hud.Slots[0].Arc.material;
            Assert.AreEqual(48f, material.GetFloat("_ThornHeight"), 0.001f);
            Assert.AreEqual(45f, material.GetFloat("_ThornHalfWidth"), 0.001f);
            var small = _hud.Slots[0].Arc.rectTransform.sizeDelta.x;

            Set("radius", 360f);
            _hud.Layout();

            Assert.AreEqual(48f, material.GetFloat("_ThornHeight"), 0.001f);
            Assert.AreEqual(45f, material.GetFloat("_ThornHalfWidth"), 0.001f);
            Assert.AreEqual(small + 360f, _hud.Slots[0].Arc.rectTransform.sizeDelta.x, 0.01f, "the quad still holds the thorn");
        }

        [Test]
        public void The_edge_fade_is_full_near_the_tip_and_zero_at_the_ends()
        {
            Assert.AreEqual(1f, RuneArcLayout.EdgeFade(0f, 48f, 14f), 0.001f);
            Assert.AreEqual(1f, RuneArcLayout.EdgeFade(-14f, 48f, 14f), 0.001f);
            Assert.AreEqual(0.5f, RuneArcLayout.EdgeFade(31f, 48f, 14f), 0.001f, "smoothstep midpoint");
            Assert.AreEqual(0f, RuneArcLayout.EdgeFade(48f, 48f, 14f), 0.001f);
            Assert.AreEqual(0f, RuneArcLayout.EdgeFade(60f, 48f, 14f), 0.001f);
        }

        [Test]
        public void The_hud_prefab_carries_the_indicator_on_a_scaled_overlay_canvas()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefab);

            var hud = prefab.GetComponentInChildren<DamageIndicatorHud>(true);

            Assert.IsNotNull(hud, "the indicator is on the HUD prefab");
            var canvas = hud.GetComponent<Canvas>();
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
            var scaler = hud.GetComponent<CanvasScaler>();
            Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode);
            Assert.AreEqual(new Vector2(1280f, 720f), scaler.referenceResolution);
            var serialized = new SerializedObject(hud);
            Assert.IsNotNull(serialized.FindProperty("arcMaterial").objectReferenceValue, "arc material");
            Assert.IsNotNull(serialized.FindProperty("tipSprite").objectReferenceValue, "tip sprite");
            Assert.AreEqual(8, serialized.FindProperty("runeSprites").arraySize, "rune glyphs");
            Assert.IsNull(hud.GetComponent<GraphicRaycaster>(), "it must not catch clicks");
            Assert.AreEqual(180f, serialized.FindProperty("radius").floatValue, 0.001f);
            Assert.AreEqual(0.20f, serialized.FindProperty("tipGap").floatValue, 0.001f);
            Assert.AreEqual(30f, serialized.FindProperty("thornHeight").floatValue, 0.001f);
            Assert.AreEqual(28f, serialized.FindProperty("thornHalfWidth").floatValue, 0.001f);
            Assert.AreEqual(26, serialized.FindProperty("runeCount").intValue);
            Assert.AreEqual(0.875f, serialized.FindProperty("tipScale").floatValue, 0.001f);
        }
    }
}

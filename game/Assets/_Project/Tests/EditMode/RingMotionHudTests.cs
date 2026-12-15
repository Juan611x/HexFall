using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // PlayerHud turning a spell change into the spell ring's pulse and glint and a health drop into the portrait ring's pulse,
    // applied as inline styles on top of the USS resting look (idle clears them back to the USS values).
    public class RingMotionHudTests
    {
        private const string HudUxml = "Assets/_Project/UI/Hud/Hud.uxml";
        private const string HudUss = "Assets/_Project/UI/Hud/Hud.uss";
        private static readonly string[] SpellLayers =
        {
            "spell-indicator-shadow", "spell-indicator-frame", "spell-indicator-inner-shadow",
            "spell-indicator-highlight", "spell-indicator-glyph",
        };
        private static readonly string[] PortraitLayers =
        {
            "player-portrait-shadow", "player-portrait-backdrop", "player-portrait-inner-shadow",
            "player-portrait-frame", "player-portrait-base", "player-portrait-robe",
        };

        private GameObject _hudObject;
        private TemplateContainer _root;
        private Texture2D _glyphA;
        private Texture2D _glyphB;

        [SetUp]
        public void SetUp()
        {
            _root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudUxml).Instantiate();
            _glyphA = new Texture2D(2, 2);
            _glyphB = new Texture2D(2, 2);
        }

        [TearDown]
        public void TearDown()
        {
            if (_hudObject != null) Object.DestroyImmediate(_hudObject);
            Object.DestroyImmediate(_glyphA);
            Object.DestroyImmediate(_glyphB);
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private PlayerHud NewHud(float[] clock)
        {
            _hudObject = new GameObject("Hud");
            var hud = _hudObject.AddComponent<PlayerHud>();
            Set(hud, "_cluster", _root.Q<InkPlayerHudElement>("player-cluster"));
            Set(hud, "_name", new Label());
            Set(hud, "_health", new Label());
            Set(hud, "_spellGlyph", _root.Q("spell-indicator-glyph"));
            Set(hud, "_spellHighlight", SpellHighlight);
            var spellLayers = new VisualElement[SpellLayers.Length];
            for (var i = 0; i < spellLayers.Length; i++) spellLayers[i] = _root.Q(SpellLayers[i]);
            Set(hud, "_spellLayers", spellLayers);
            hud.Clock = () => clock[0];
            return hud;
        }

        private static PlayerStatus Status(int health) => new PlayerStatus("Wizard", health, 100, 3, 3);

        private VisualElement Frame => _root.Q("player-portrait-frame");
        private VisualElement SpellFrame => _root.Q("spell-indicator-frame");
        private VisualElement SpellHighlight => _root.Q("spell-indicator-highlight");

        private static string Rule(string selector)
        {
            var uss = File.ReadAllText(HudUss);
            var start = uss.LastIndexOf(selector + " {", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, selector + " rule exists");
            return uss.Substring(start, uss.IndexOf('}', start) - start);
        }

        private static string Num(float value) => value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        // ---- the resting values the code multiplies must match the USS ----

        [Test]
        public void The_code_rest_constants_match_the_uss()
        {
            StringAssert.Contains("scale: " + Num(RingMotion.PortraitRestScale) + " ", Rule(".hud-player__portrait-frame"));
            StringAssert.Contains("opacity: " + Num(RingMotion.HighlightRestOpacity) + ";", Rule(".hud-spell__highlight"));
        }

        // ---- portrait pulse ----

        [Test]
        public void A_health_drop_pulses_every_portrait_layer_around_the_resting_scale()
        {
            var clock = new[] { 1f };
            var hud = NewHud(clock);
            hud.Show(Status(100));
            hud.Show(Status(80));

            clock[0] = 1f + RingPulse.DefaultDuration * 0.5f;
            hud.RefreshMotion();

            var expected = RingMotion.PortraitRestScale * (1f + RingPulse.DefaultPeakGrowth);
            foreach (var layer in PortraitLayers)
            {
                var scale = _root.Q(layer).style.scale;
                Assert.AreEqual(StyleKeyword.Undefined, scale.keyword, layer);
                Assert.AreEqual(expected, scale.value.value.x, 1e-3f, layer);
                Assert.AreEqual(expected, scale.value.value.y, 1e-3f, layer);
            }
        }

        [Test]
        public void The_pulse_clears_back_to_the_uss_values_once_it_settles()
        {
            var clock = new[] { 1f };
            var hud = NewHud(clock);
            hud.Show(Status(100));
            hud.Show(Status(80));

            clock[0] = 1f + RingPulse.DefaultDuration + 0.01f;
            hud.RefreshMotion();

            foreach (var layer in PortraitLayers)
                Assert.AreEqual(StyleKeyword.Null, _root.Q(layer).style.scale.keyword, layer);
        }

        [Test]
        public void No_pulse_for_the_first_status_the_placeholder_or_a_heal()
        {
            var clock = new[] { 1f };
            var hud = NewHud(clock);
            hud.ShowPlaceholder();
            hud.Show(Status(40));
            hud.Show(Status(90));
            clock[0] = 1.2f;
            hud.RefreshMotion();
            Assert.AreEqual(StyleKeyword.Null, Frame.style.scale.keyword);
        }

        [Test]
        public void A_second_hit_restarts_the_pulse()
        {
            var clock = new[] { 1f };
            var hud = NewHud(clock);
            hud.Show(Status(100));
            hud.Show(Status(80));
            clock[0] = 1.3f;
            hud.Show(Status(60));
            clock[0] = 1.3f + RingPulse.DefaultDuration * 0.5f;
            hud.RefreshMotion();
            Assert.AreEqual(RingMotion.PortraitRestScale * (1f + RingPulse.DefaultPeakGrowth), Frame.style.scale.value.value.x, 1e-3f);
        }

        // ---- spell pulse ----

        [Test]
        public void The_first_spell_glyph_is_the_baseline_and_does_not_pulse()
        {
            var clock = new[] { 1f };
            var hud = NewHud(clock);
            hud.SetSpellGlyph(_glyphA);
            clock[0] = 1f + RingPulse.DefaultDuration * 0.5f;
            hud.RefreshMotion();
            foreach (var layer in SpellLayers) Assert.AreEqual(StyleKeyword.Null, _root.Q(layer).style.scale.keyword, layer);
        }

        [Test]
        public void A_spell_change_pulses_every_spell_ring_layer_then_settles()
        {
            var clock = new[] { 1f };
            var hud = NewHud(clock);
            hud.SetSpellGlyph(_glyphA);
            hud.SetSpellGlyph(_glyphB);

            clock[0] = 1f + RingPulse.DefaultDuration * 0.5f;
            hud.RefreshMotion();
            foreach (var layer in SpellLayers)
            {
                var scale = _root.Q(layer).style.scale;
                Assert.AreEqual(StyleKeyword.Undefined, scale.keyword, layer);
                Assert.AreEqual(1f + RingPulse.DefaultPeakGrowth, scale.value.value.x, 1e-3f, layer);
                Assert.AreEqual(1f + RingPulse.DefaultPeakGrowth, scale.value.value.y, 1e-3f, layer);
            }

            clock[0] = 1f + RingPulse.DefaultDuration + 0.01f;
            hud.RefreshMotion();
            foreach (var layer in SpellLayers) Assert.AreEqual(StyleKeyword.Null, _root.Q(layer).style.scale.keyword, layer);
        }

        // ---- spell glint (together with the spell pulse) ----

        [Test]
        public void The_spell_highlight_rests_invisible_with_no_inline_styles()
        {
            var clock = new[] { 1f };
            var hud = NewHud(clock);
            hud.SetSpellGlyph(_glyphA);
            hud.RefreshMotion();
            Assert.AreEqual(StyleKeyword.Null, SpellHighlight.style.opacity.keyword);
            Assert.AreEqual(StyleKeyword.Null, SpellHighlight.style.rotate.keyword);
        }

        [Test]
        public void A_spell_change_flashes_and_rotates_the_spell_highlight_then_settles()
        {
            var clock = new[] { 1f };
            var hud = NewHud(clock);
            hud.SetSpellGlyph(_glyphA);
            hud.SetSpellGlyph(_glyphB);

            clock[0] = 1f + RingGlint.DefaultDuration * 0.5f;
            hud.RefreshMotion();
            Assert.AreEqual(StyleKeyword.Undefined, SpellHighlight.style.rotate.keyword);
            var degrees = SpellHighlight.style.rotate.value.angle.ToDegrees();
            Assert.Greater(degrees, 0f);
            Assert.Less(degrees, 360f);
            Assert.AreEqual(1f, SpellHighlight.style.opacity.value, 1e-3f);

            clock[0] = 1f + RingGlint.DefaultDuration + 0.01f;
            hud.RefreshMotion();
            Assert.AreEqual(StyleKeyword.Null, SpellHighlight.style.rotate.keyword);
            Assert.AreEqual(StyleKeyword.Null, SpellHighlight.style.opacity.keyword);
        }

        [Test]
        public void The_glint_and_the_pulse_share_the_spell_change_trigger()
        {
            var clock = new[] { 1f };
            var hud = NewHud(clock);
            hud.SetSpellGlyph(_glyphA);
            hud.SetSpellGlyph(_glyphB);
            clock[0] = 1f + RingPulse.DefaultDuration * 0.5f;
            hud.RefreshMotion();
            Assert.AreEqual(StyleKeyword.Undefined, SpellFrame.style.scale.keyword, "pulse");
            Assert.AreEqual(StyleKeyword.Undefined, SpellHighlight.style.rotate.keyword, "glint");
        }

        [Test]
        public void The_first_glyph_and_an_unchanged_glyph_do_not_glint_but_the_base_spell_does()
        {
            var clock = new[] { 1f };
            var hud = NewHud(clock);
            hud.SetSpellGlyph(_glyphA);
            hud.SetSpellGlyph(_glyphA);
            clock[0] = 1.2f;
            hud.RefreshMotion();
            Assert.AreEqual(StyleKeyword.Null, SpellHighlight.style.rotate.keyword, "no change, no glint");

            hud.SetSpellGlyph(null);
            clock[0] = 1.2f + RingGlint.DefaultDuration * 0.5f;
            hud.RefreshMotion();
            Assert.AreEqual(StyleKeyword.Undefined, SpellHighlight.style.rotate.keyword, "back to the base spell is a change");
        }

        [Test]
        public void Showing_the_placeholder_stops_a_running_glint()
        {
            var clock = new[] { 1f };
            var hud = NewHud(clock);
            hud.SetSpellGlyph(_glyphA);
            hud.SetSpellGlyph(_glyphB);
            clock[0] = 1.1f;
            hud.RefreshMotion();
            Assert.AreEqual(StyleKeyword.Undefined, SpellHighlight.style.rotate.keyword);
            hud.ShowPlaceholder();
            Assert.AreEqual(StyleKeyword.Null, SpellHighlight.style.rotate.keyword);
            Assert.AreEqual(StyleKeyword.Null, SpellHighlight.style.opacity.keyword);
        }

        [Test]
        public void An_idle_glint_does_not_write_styles_over_a_later_outside_change()
        {
            var clock = new[] { 1f };
            var hud = NewHud(clock);
            hud.RefreshMotion();
            SpellHighlight.style.opacity = 0.3f;
            hud.RefreshMotion();
            Assert.AreEqual(0.3f, SpellHighlight.style.opacity.value, 1e-6f, "idle frames skip the style writes");
        }

        [Test]
        public void The_spell_pulse_leaves_the_indicator_container_scale_alone()
        {
            var clock = new[] { 1f };
            var hud = NewHud(clock);
            hud.SetSpellGlyph(_glyphA);
            hud.SetSpellGlyph(_glyphB);
            clock[0] = 1f + RingPulse.DefaultDuration * 0.5f;
            hud.RefreshMotion();
            Assert.AreEqual(StyleKeyword.Null, _root.Q("spell-indicator").style.scale.keyword);
        }

        [Test]
        public void The_same_glyph_again_does_not_restart_the_pulse_but_clearing_to_the_base_spell_does()
        {
            var clock = new[] { 1f };
            var hud = NewHud(clock);
            hud.SetSpellGlyph(_glyphA);
            hud.SetSpellGlyph(_glyphA);
            clock[0] = 1.2f;
            hud.RefreshMotion();
            Assert.AreEqual(StyleKeyword.Null, SpellFrame.style.scale.keyword, "no change, no pulse");

            hud.SetSpellGlyph(null);
            clock[0] = 1.2f + RingPulse.DefaultDuration * 0.5f;
            hud.RefreshMotion();
            Assert.AreEqual(StyleKeyword.Undefined, SpellFrame.style.scale.keyword, "back to the base spell is a change");
        }

        [Test]
        public void Enabling_the_hud_again_starts_a_fresh_spell_baseline()
        {
            var clock = new[] { 1f };
            var hud = NewHud(clock);
            hud.SetSpellGlyph(_glyphA);
            hud.ShowPlaceholder();
            hud.SetSpellGlyph(_glyphB);
            clock[0] = 1.2f;
            hud.RefreshMotion();
            Assert.AreEqual(StyleKeyword.Null, SpellFrame.style.scale.keyword);
        }

        [Test]
        public void An_idle_pulse_does_not_write_styles_over_a_later_outside_change()
        {
            var clock = new[] { 1f };
            var hud = NewHud(clock);
            hud.RefreshMotion();
            Frame.style.scale = new StyleScale(new Scale(new Vector3(2f, 2f, 1f)));
            hud.RefreshMotion();
            Assert.AreEqual(2f, Frame.style.scale.value.value.x, "idle frames skip the style writes");
        }

        [Test]
        public void Without_the_skin_elements_the_motion_calls_do_not_throw()
        {
            _hudObject = new GameObject("Hud");
            var hud = _hudObject.AddComponent<PlayerHud>();
            Assert.DoesNotThrow(() => hud.SetSpellGlyph(_glyphA));
            Assert.DoesNotThrow(() => hud.RefreshMotion());
            var bare = new InkPlayerHudElement();
            Assert.DoesNotThrow(() => bare.SetPulse(1.04f));
        }
    }
}

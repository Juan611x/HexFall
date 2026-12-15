using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace HexFall.UI.Tests
{
    // The player cluster is skinned with generated art: textures with UI import settings, a Hud.uxml structure
    // the cluster controller drives, and a fill that is clipped (never squashed) by a mask whose width is the health.
    public class PlayerHudSkinTests
    {
        private const string HudUxml = "Assets/_Project/UI/Hud/Hud.uxml";
        private const string HudUss = "Assets/_Project/UI/Hud/Hud.uss";
        private const string TextureFolder = "Assets/_Project/UI/Textures/Hud/";

        // The two portrait bases plus one baked robe per pose and wizard colour.
        private static readonly string[] Textures = BuildTextureList();

        private static string[] BuildTextureList()
        {
            var files = new System.Collections.Generic.List<string>
            {
                "T_Hud_HealthBarFrame.png", "T_Hud_HealthBarFill.png", "T_Hud_PortraitFrame.png",
                "T_Hud_PortraitBackdrop.png", "T_Hud_ShieldCharge.png", "T_Hud_SpellFrame.png",
                "T_Hud_Portrait_Idle_Base.png", "T_Hud_Portrait_Hit_Base.png",
                "T_Hud_PortraitShadow.png", "T_Hud_PortraitInnerShadow.png",
                "T_Hud_SpellShadow.png", "T_Hud_SpellInnerShadow.png", "T_Hud_SpellHighlight.png",
            };
            foreach (var pose in new[] { "Idle", "Hit" })
                foreach (var color in System.Enum.GetNames(typeof(HexFall.Player.WizardColor)))
                    files.Add($"T_Hud_Portrait_{pose}_Robe_{color}.png");
            return files.ToArray();
        }

        private static readonly string[] ClusterParts =
        {
            "player-portrait-shadow", "player-portrait-inner-shadow",
            "player-portrait-backdrop", "player-portrait-frame", "player-portrait-base", "player-portrait-robe", "player-health-bar",
            "player-health-fill-mask", "player-health-fill", "player-shields",
        };

        private static InkPlayerHudElement Cluster()
        {
            var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudUxml);
            Assert.IsNotNull(uxml, "Hud.uxml loads");
            var root = uxml.Instantiate();
            var cluster = root.Q<InkPlayerHudElement>("player-cluster");
            Assert.IsNotNull(cluster, "the cluster is in Hud.uxml");
            return cluster;
        }

        [TestCaseSource(nameof(Textures))]
        public void Textures_exist_with_ui_import_settings(string file)
        {
            var path = TextureFolder + file;
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>(path), file + " is imported");
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.IsNotNull(importer, file + " has an importer");
            Assert.AreEqual(TextureImporterType.Default, importer.textureType, file);
            // Every HUD texture is drawn at roughly half its source size, so it needs mipmaps (blended trilinearly)
            // or the downscale skips texels and curved edges alias into saw-teeth.
            Assert.IsTrue(importer.mipmapEnabled, file + " mipmaps");
            Assert.AreEqual(FilterMode.Trilinear, importer.filterMode, file + " filter");
            Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression, file + " compression");
            Assert.IsTrue(importer.alphaIsTransparency, file + " alphaIsTransparency");
            Assert.IsTrue(importer.sRGBTexture, file + " sRGB");
            Assert.GreaterOrEqual(importer.maxTextureSize, 1024, file + " max size");
            Assert.AreEqual(TextureImporterNPOTScale.None, importer.npotScale, file + " npot");
            // Repeat makes filtering (and mipmaps) at one edge sample the opposite edge, so art touching the bottom
            // row (the portrait's circle cut) leaks a line above the top. HUD textures are never tiled.
            Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapModeU, file + " wrap U");
            Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapModeV, file + " wrap V");
        }

        // The art is re-extracted from the 4x template at 2x (frames, backdrop, spell, shield) and 1.5x (health bar and
        // fill, so they stay under the 1024 default max size) of the original 1x extraction, so 1440p and 4K never
        // stretch it. Hud.uss boxes are on-screen px and did not change: only the texel density did. Shadows are
        // padded by 20 original px (40 here) on every side.
        [TestCase("T_Hud_PortraitFrame.png", 504, 476)]
        [TestCase("T_Hud_PortraitBackdrop.png", 314, 314)]
        [TestCase("T_Hud_PortraitInnerShadow.png", 504, 476)]
        [TestCase("T_Hud_PortraitShadow.png", 584, 556)]
        [TestCase("T_Hud_SpellFrame.png", 474, 474)]
        [TestCase("T_Hud_SpellInnerShadow.png", 474, 474)]
        [TestCase("T_Hud_SpellHighlight.png", 474, 474)]
        [TestCase("T_Hud_SpellShadow.png", 554, 554)]
        [TestCase("T_Hud_HealthBarFrame.png", 974, 75)]
        [TestCase("T_Hud_HealthBarFill.png", 855, 44)]
        [TestCase("T_Hud_ShieldCharge.png", 134, 162)]
        public void Hud_textures_are_exported_at_the_high_resolution_size(string file, int width, int height)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + file);
            Assert.IsNotNull(texture, file);
            Assert.AreEqual(width, texture.width, file + " width");
            Assert.AreEqual(height, texture.height, file + " height");
        }

        [TestCaseSource(nameof(ClusterParts))]
        public void Hud_uxml_cluster_has_the_skin_parts(string part)
        {
            Assert.IsNotNull(Cluster().Q(part), part);
        }

        [Test]
        public void Portrait_layers_stack_frame_over_backdrop_then_base_then_robe()
        {
            var cluster = Cluster();
            var order = new System.Collections.Generic.List<string>();
            foreach (var child in cluster.Children()) order.Add(child.name);
            var backdrop = order.IndexOf("player-portrait-backdrop");
            var frame = order.IndexOf("player-portrait-frame");
            var portraitBase = order.IndexOf("player-portrait-base");
            var robe = order.IndexOf("player-portrait-robe");
            Assert.Less(backdrop, frame);
            Assert.Less(frame, portraitBase, "the bust is drawn above the frame so the hat overlaps the ring");
            Assert.Less(portraitBase, robe, "the tinted robe is drawn above the base");
        }

        [Test]
        public void The_portrait_placeholder_label_is_gone()
        {
            Assert.IsNull(Cluster().Q("player-portrait"));
        }

        [TestCase("player-portrait-base", "hud-player__portrait-base")]
        [TestCase("player-portrait-robe", "hud-player__portrait-robe")]
        public void Portrait_layers_are_classed_and_never_block_the_pointer(string name, string cls)
        {
            var layer = Cluster().Q(name);
            Assert.IsTrue(layer.ClassListContains(cls));
            Assert.AreEqual(PickingMode.Ignore, layer.pickingMode);
        }

        [Test]
        public void Portrait_shading_layers_wrap_the_frame_under_the_bust()
        {
            var order = new System.Collections.Generic.List<string>();
            foreach (var child in Cluster().Children()) order.Add(child.name);
            string[] expected =
            {
                "player-portrait-shadow", "player-portrait-backdrop", "player-portrait-inner-shadow", "player-portrait-frame",
                "player-portrait-base", "player-portrait-robe",
            };
            var last = -1;
            foreach (var name in expected)
            {
                var index = order.IndexOf(name);
                Assert.Greater(index, last, name + " is drawn after the previous layer");
                last = index;
            }
        }

        [Test]
        public void Spell_indicator_layers_stack_shadow_frame_inner_shadow_highlight_glyph()
        {
            var indicator = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudUxml).Instantiate().Q("spell-indicator");
            var order = new System.Collections.Generic.List<string>();
            foreach (var child in indicator.Children()) order.Add(child.name);
            CollectionAssert.AreEqual(
                new[]
                {
                    "spell-indicator-shadow", "spell-indicator-frame", "spell-indicator-inner-shadow",
                    "spell-indicator-highlight", "spell-indicator-glyph",
                }, order);
            foreach (var child in indicator.Children()) Assert.AreEqual(PickingMode.Ignore, child.pickingMode, child.name);
        }

        [Test]
        public void Only_the_spell_ring_has_a_highlight_and_it_rests_invisible()
        {
            var uss = File.ReadAllText(HudUss);
            var uxml = File.ReadAllText("Assets/_Project/UI/Hud/Hud.uxml");
            StringAssert.DoesNotContain("portrait-highlight", uss);
            StringAssert.DoesNotContain("portrait-highlight", uxml);
            StringAssert.DoesNotContain("PortraitHighlight", uss);
            Assert.IsFalse(File.Exists(TextureFolder + "T_Hud_PortraitHighlight.png"));
            Assert.IsTrue(File.Exists(TextureFolder + "T_Hud_SpellHighlight.png"));
            // The standalone rule (the last one: the shared layout rule lists the selector too) holds the resting opacity.
            var start = uss.LastIndexOf(".hud-spell__highlight {", System.StringComparison.Ordinal);
            StringAssert.Contains("opacity: 0;", uss.Substring(start, uss.IndexOf('}', start) - start));
        }

        [Test]
        public void Hud_uss_draws_the_shadow_at_partial_opacity_below_the_frame()
        {
            StringAssert.Contains("opacity:", Rule(".hud-player__portrait-shadow"));
            StringAssert.Contains("opacity:", Rule(".hud-spell__shadow"));
        }

        [Test]
        public void Hud_uss_references_every_texture()
        {
            var uss = File.ReadAllText(HudUss);
            foreach (var file in Textures) StringAssert.Contains(file, uss);
        }

        [Test]
        public void Spell_indicator_is_its_own_block_in_the_hud_root_with_the_glyph_inside()
        {
            var root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudUxml).Instantiate();
            var indicator = root.Q("spell-indicator");
            Assert.IsNotNull(indicator, "the indicator is in Hud.uxml");
            Assert.IsNotNull(indicator.Q("spell-indicator-glyph"), "the glyph is a child of the indicator");
            Assert.IsNull(root.Q("player-cluster").Q("spell-indicator"), "it is not part of the player cluster");
        }

        [Test]
        public void Hud_uss_scales_the_cluster_and_defaults_the_spell_glyph_to_air()
        {
            var uss = File.ReadAllText(HudUss);
            StringAssert.Contains("T_Hud_SpellFrame.png", uss);
            StringAssert.Contains("T_Glyph_Air.png", uss);
            StringAssert.Contains("scale: 0.8 0.8", uss);
            StringAssert.Contains("transform-origin: left bottom", uss);
            StringAssert.Contains("transform-origin: right bottom", uss);
        }

        [Test]
        public void Hud_uss_places_the_shield_row_below_the_health_bar()
        {
            var uss = File.ReadAllText(HudUss);
            var start = uss.IndexOf(".hud-player__shields {", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, "the shield row rule exists");
            var rule = uss.Substring(start, uss.IndexOf('}', start) - start);
            StringAssert.Contains("top: 101px;", rule);
        }

        private static string Rule(string selector)
        {
            var uss = File.ReadAllText(HudUss);
            var start = uss.IndexOf(selector + " {", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, selector + " rule exists");
            return uss.Substring(start, uss.IndexOf('}', start) - start);
        }

        [Test]
        public void Shield_icons_are_15_percent_bigger_and_further_apart()
        {
            var rule = Rule(".hud-player__shield");
            StringAssert.Contains("width: 31px;", rule);
            StringAssert.Contains("height: 37px;", rule);
            StringAssert.Contains("margin-right: 8px;", rule);
        }

        [Test]
        public void The_portrait_backdrop_frame_and_layers_grow_26_5_percent_around_the_hole_centre()
        {
            foreach (var selector in new[] { ".hud-player__portrait-backdrop", ".hud-player__portrait-frame", ".hud-player__portrait-base", ".hud-player__portrait-robe" })
                StringAssert.Contains("scale: 1.265 1.265;", Rule(selector), selector);
        }

        [Test]
        public void The_shared_hud_prefab_is_a_full_resolution_overlay_outside_the_psx_post_pass()
        {
            // The PSX composite runs at the URP render scale (half resolution), which blurred and dithered the HUD art.
            // The game keeps its PSX look; the HUD draws as a crisp screen overlay at full resolution.
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/Hud.prefab");
            var target = prefab.GetComponent<PsxUiTarget>();
            Assert.IsNotNull(target, "PsxUiTarget on the Hud prefab");
            Assert.IsTrue(target.enabled, "the PSX target is enabled");
            Assert.IsFalse(target.PsxUiEnabled, "the PSX composite is off for the HUD");

            var settings = new SerializedObject(target).FindProperty("panelSettings").objectReferenceValue;
            Assert.AreEqual(prefab.GetComponent<UIDocument>().panelSettings, settings,
                "the PSX target copies the HUD document's own panel settings");
        }

        [Test]
        public void Fill_mask_width_follows_the_health_fraction_and_the_fill_keeps_its_size()
        {
            var cluster = Cluster();
            var mask = cluster.Q("player-health-fill-mask");
            var fill = cluster.Q("player-health-fill");

            cluster.SetStatus(0.4f, new[] { SealState.Intact });
            Assert.AreEqual(LengthUnit.Percent, mask.style.width.value.unit);
            Assert.AreEqual(40f, mask.style.width.value.value, 0.001f);

            cluster.SetStatus(1f, new[] { SealState.Intact });
            Assert.AreEqual(100f, mask.style.width.value.value, 0.001f);

            cluster.SetStatus(0f, new SealState[0]);
            Assert.AreEqual(0f, mask.style.width.value.value, 0.001f);

            Assert.AreEqual(StyleKeyword.Null, fill.style.width.keyword, "the fill is sized by USS, never by the fraction");
        }

        [Test]
        public void Health_fraction_is_clamped()
        {
            var cluster = Cluster();
            var mask = cluster.Q("player-health-fill-mask");
            cluster.SetStatus(-3f, new SealState[0]);
            Assert.AreEqual(0f, mask.style.width.value.value, 0.001f);
            cluster.SetStatus(7f, new SealState[0]);
            Assert.AreEqual(100f, mask.style.width.value.value, 0.001f);
        }

        [Test]
        public void Shields_show_one_icon_per_seal_with_intact_and_spent_classes()
        {
            var cluster = Cluster();
            var shields = cluster.Q("player-shields");

            cluster.SetStatus(0.4f, new[] { SealState.Intact, SealState.Intact, SealState.Spent });
            Assert.AreEqual(3, shields.childCount);
            Assert.AreEqual(2, shields.Query(className: "hud-player__shield--intact").ToList().Count);
            Assert.AreEqual(1, shields.Query(className: "hud-player__shield--spent").ToList().Count);
            foreach (var child in shields.Children()) Assert.IsTrue(child.ClassListContains("hud-player__shield"));

            cluster.SetStatus(1f, new[] { SealState.Intact, SealState.Intact, SealState.Intact, SealState.Intact, SealState.Intact });
            Assert.AreEqual(5, shields.childCount);

            cluster.SetStatus(0f, new SealState[0]);
            Assert.AreEqual(0, shields.childCount);
        }

        [Test]
        public void Shield_icons_are_reused_and_switch_state_in_place()
        {
            var cluster = Cluster();
            var shields = cluster.Q("player-shields");
            cluster.SetStatus(1f, new[] { SealState.Intact, SealState.Intact });
            var first = shields[0];

            cluster.SetStatus(1f, new[] { SealState.Spent, SealState.Intact });

            Assert.AreSame(first, shields[0]);
            Assert.IsTrue(first.ClassListContains("hud-player__shield--spent"));
            Assert.IsFalse(first.ClassListContains("hud-player__shield--intact"));
        }

        [Test]
        public void Null_seals_show_no_shields()
        {
            var cluster = Cluster();
            cluster.SetStatus(0.5f, null);
            Assert.AreEqual(0, cluster.Q("player-shields").childCount);
        }

        [Test]
        public void Set_status_does_not_throw_without_the_skin_children()
        {
            var bare = new InkPlayerHudElement();
            Assert.DoesNotThrow(() => bare.SetStatus(0.5f, new[] { SealState.Intact }));
        }
    }
}

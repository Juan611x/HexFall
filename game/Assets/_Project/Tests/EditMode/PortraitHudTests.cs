using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // The wizard portrait in the player cluster: USS-driven pose swap, the baked robe skin picked by suit colour and
    // PlayerHud turning health drops into the hit pose.
    public class PortraitHudTests
    {
        private const string HudUxml = "Assets/_Project/UI/Hud/Hud.uxml";
        private const string HudUss = "Assets/_Project/UI/Hud/Hud.uss";
        private const string HitClass = "hud-player--hit";

        private GameObject _hudObject;

        [TearDown]
        public void TearDown()
        {
            if (_hudObject != null) Object.DestroyImmediate(_hudObject);
        }

        private static InkPlayerHudElement Cluster() =>
            AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudUxml).Instantiate().Q<InkPlayerHudElement>("player-cluster");

        private static string Rule(string selector)
        {
            var uss = File.ReadAllText(HudUss);
            var start = uss.IndexOf(selector + " {", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, selector + " rule exists");
            return uss.Substring(start, uss.IndexOf('}', start) - start);
        }

        // ---- USS ----

        [TestCase(".hud-player__portrait-base")]
        [TestCase(".hud-player__portrait-robe")]
        public void The_portrait_layers_put_the_texture_hole_centre_on_the_frame_hole_centre(string selector)
        {
            var rule = Rule(selector);
            StringAssert.Contains("left: 12px;", rule);
            StringAssert.Contains("top: -8.5px;", rule);
            StringAssert.Contains("width: 107.5px;", rule);
            StringAssert.Contains("height: 127px;", rule);
            StringAssert.Contains("transform-origin: 54px 84px;", rule);
            StringAssert.Contains("-unity-background-scale-mode: scale-to-fit;", rule);
        }

        [Test]
        public void The_idle_art_is_the_default_and_the_hit_class_swaps_to_the_hit_art()
        {
            StringAssert.Contains("T_Hud_Portrait_Idle_Base.png", Rule(".hud-player__portrait-base"));
            StringAssert.Contains("T_Hud_Portrait_Hit_Base.png", Rule(".hud-player--hit .hud-player__portrait-base"));
            foreach (var color in System.Enum.GetNames(typeof(HexFall.Player.WizardColor)))
            {
                var cls = ".hud-player__portrait-robe--" + color.ToLowerInvariant();
                StringAssert.Contains($"T_Hud_Portrait_Idle_Robe_{color}.png", Rule(cls));
                StringAssert.Contains($"T_Hud_Portrait_Hit_Robe_{color}.png", Rule(".hud-player--hit " + cls));
            }
        }

        // ---- the cluster element ----

        [Test]
        public void The_idle_pose_has_no_hit_class_and_the_hit_pose_adds_it()
        {
            var cluster = Cluster();
            cluster.SetPortrait(PortraitPose.Hit, Color.white);
            Assert.IsTrue(cluster.ClassListContains(HitClass));
            cluster.SetPortrait(PortraitPose.Idle, Color.white);
            Assert.IsFalse(cluster.ClassListContains(HitClass));
        }

        [Test]
        public void The_robe_skin_goes_to_the_robe_layer_only_and_nothing_is_tinted()
        {
            var cluster = Cluster();
            cluster.SetPortrait(PortraitPose.Idle, new Color32(210, 36, 40, 255));
            var robe = cluster.Q("player-portrait-robe");
            Assert.IsTrue(robe.ClassListContains("hud-player__portrait-robe--red"));
            Assert.IsFalse(cluster.Q("player-portrait-base").ClassListContains("hud-player__portrait-robe--red"));
            Assert.AreEqual(StyleKeyword.Null, robe.style.unityBackgroundImageTintColor.keyword, "the art is baked, never tinted");
        }

        [Test]
        public void Changing_the_colour_swaps_the_robe_skin_class()
        {
            var cluster = Cluster();
            cluster.SetPortrait(PortraitPose.Idle, new Color32(210, 36, 40, 255));
            cluster.SetPortrait(PortraitPose.Hit, new Color32(32, 43, 76, 255));
            var robe = cluster.Q("player-portrait-robe");
            Assert.IsTrue(robe.ClassListContains("hud-player__portrait-robe--blue"));
            Assert.IsFalse(robe.ClassListContains("hud-player__portrait-robe--red"), "only one skin at a time");
        }

        [Test]
        public void Set_portrait_does_not_throw_without_the_skin_children()
        {
            var bare = new InkPlayerHudElement();
            Assert.DoesNotThrow(() => bare.SetPortrait(PortraitPose.Hit, Color.red));
        }

        // ---- PlayerHud ----

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private PlayerHud NewHud(InkPlayerHudElement cluster, float[] clock)
        {
            _hudObject = new GameObject("Hud");
            var hud = _hudObject.AddComponent<PlayerHud>();
            Set(hud, "_cluster", cluster);
            Set(hud, "_name", new Label());
            Set(hud, "_health", new Label());
            hud.Clock = () => clock[0];
            return hud;
        }

        private static PlayerStatus Status(int health) => new PlayerStatus("Wizard", health, 100, 3, 3);

        [Test]
        public void PlayerHud_is_the_portrait_view()
        {
            Assert.IsTrue(typeof(IPortraitView).IsAssignableFrom(typeof(PlayerHud)));
        }

        [Test]
        public void A_health_drop_shows_the_hit_pose_and_it_returns_to_idle_after_the_duration()
        {
            var cluster = Cluster();
            var clock = new[] { 1f };
            var hud = NewHud(cluster, clock);

            hud.Show(Status(100));
            Assert.IsFalse(cluster.ClassListContains(HitClass), "the first status is not a hit");

            hud.Show(Status(80));
            Assert.IsTrue(cluster.ClassListContains(HitClass));

            clock[0] = 1.7f;
            hud.RefreshPortrait();
            Assert.IsTrue(cluster.ClassListContains(HitClass), "still within the 0.75 s hit duration");

            clock[0] = 1.8f;
            hud.RefreshPortrait();
            Assert.IsFalse(cluster.ClassListContains(HitClass));
        }

        [Test]
        public void The_placeholder_status_is_not_the_hit_baseline()
        {
            var cluster = Cluster();
            var hud = NewHud(cluster, new[] { 1f });
            hud.ShowPlaceholder();
            Assert.IsFalse(cluster.ClassListContains(HitClass), "the placeholder is idle");

            hud.Show(Status(40));
            Assert.IsFalse(cluster.ClassListContains(HitClass), "the first live status is not a hit");

            hud.Show(Status(30));
            Assert.IsTrue(cluster.ClassListContains(HitClass), "a later drop still is");
        }

        [Test]
        public void Enabling_the_hud_again_while_damaged_starts_a_fresh_baseline()
        {
            var cluster = Cluster();
            var hud = NewHud(cluster, new[] { 1f });
            hud.Show(Status(100));
            hud.Show(Status(50));
            Assert.IsTrue(cluster.ClassListContains(HitClass));

            hud.ShowPlaceholder();
            Assert.IsFalse(cluster.ClassListContains(HitClass), "the pose is idle after enable");

            hud.Show(Status(50));
            Assert.IsFalse(cluster.ClassListContains(HitClass), "the first live status after enable is not a hit");
        }

        [Test]
        public void A_heal_is_not_a_hit()
        {
            var cluster = Cluster();
            var hud = NewHud(cluster, new[] { 0f });
            hud.Show(Status(50));
            hud.Show(Status(100));
            Assert.IsFalse(cluster.ClassListContains(HitClass));
        }

        [Test]
        public void The_suit_color_reaches_the_robe_and_survives_a_pose_change()
        {
            var cluster = Cluster();
            var hud = NewHud(cluster, new[] { 0f });
            hud.SetPortraitColor(new Color32(140, 60, 200, 255));
            var robe = cluster.Q("player-portrait-robe");
            Assert.IsTrue(robe.ClassListContains("hud-player__portrait-robe--purple"));

            hud.Show(Status(100));
            hud.Show(Status(60));
            Assert.IsTrue(cluster.ClassListContains(HitClass));
            Assert.IsTrue(robe.ClassListContains("hud-player__portrait-robe--purple"));
        }

        [Test]
        public void Without_a_cluster_the_portrait_calls_do_not_throw()
        {
            _hudObject = new GameObject("Hud");
            var hud = _hudObject.AddComponent<PlayerHud>();
            Assert.DoesNotThrow(() => hud.SetPortraitColor(Color.red));
            Assert.DoesNotThrow(() => hud.RefreshPortrait());
        }
    }
}

using System;
using System.IO;
using HexFall.Player;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The baked portrait robes: which skin a suit colour picks (and the fallback for a colour outside the palette)
    // and the art itself (the base layer is cut out under the robe so no white cloth shows through the tint).
    public class PortraitRobeTests
    {
        private const string TextureFolder = "Assets/_Project/UI/Textures/Hud/";

        private static readonly WizardColor[] Colors = (WizardColor[])Enum.GetValues(typeof(WizardColor));

        // ---- the colour -> skin lookup ----

        [TestCaseSource(nameof(Colors))]
        public void Every_palette_colour_picks_its_own_skin(WizardColor color)
        {
            var skin = PortraitRobes.NearestName(WizardPalette.SuitColor(color));
            Assert.AreEqual(color.ToString().ToLowerInvariant(), skin);
        }

        [Test]
        public void The_skin_names_cover_every_wizard_colour_once()
        {
            Assert.AreEqual(Colors.Length, PortraitRobes.Names.Length);
            foreach (var color in Colors) CollectionAssert.Contains(PortraitRobes.Names, color.ToString().ToLowerInvariant());
        }

        [Test]
        public void The_reference_colours_mirror_the_wizard_palette()
        {
            foreach (var color in Colors)
            {
                var expected = (Color32)WizardPalette.SuitColor(color);
                var actual = PortraitRobes.Reference(color.ToString().ToLowerInvariant());
                Assert.AreEqual(expected.r, actual.r, color + " r");
                Assert.AreEqual(expected.g, actual.g, color + " g");
                Assert.AreEqual(expected.b, actual.b, color + " b");
            }
        }

        [Test]
        public void A_colour_outside_the_palette_falls_back_to_the_nearest_palette_skin()
        {
            Assert.AreEqual("red", PortraitRobes.NearestName(new Color32(230, 20, 30, 255)));
            Assert.AreEqual("orange", PortraitRobes.NearestName(new Color32(255, 140, 0, 255)));
            Assert.AreEqual("blue", PortraitRobes.NearestName(new Color32(0, 0, 0, 255)));
            Assert.AreEqual("gray", PortraitRobes.NearestName(Color.white), "white (no colour chosen yet) is the plain gray robe");
        }

        [Test]
        public void The_class_name_is_the_skin_name_after_the_robe_prefix()
        {
            Assert.AreEqual("hud-player__portrait-robe--yellow", PortraitRobes.ClassFor(new Color32(255, 225, 40, 255)));
        }

        // ---- the art ----

        private static Texture2D Load(string file)
        {
            var bytes = File.ReadAllBytes(TextureFolder + file);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(ImageConversion.LoadImage(texture, bytes), file);
            return texture;
        }

        // Alpha of a pixel counted from the top-left of the image, as 0..255.
        private static int Alpha(Texture2D texture, int x, int y) =>
            Mathf.RoundToInt(texture.GetPixel(x, texture.height - 1 - y).a * 255f);

        [TestCase("Idle")]
        [TestCase("Hit")]
        public void The_portrait_art_keeps_the_original_framing(string pose)
        {
            // 2x the 215x254 original: the USS positions (hole centre at 108,168 in the original) stay valid.
            var texture = Load($"T_Hud_Portrait_{pose}_Base.png");
            Assert.AreEqual(430, texture.width);
            Assert.AreEqual(508, texture.height);
            Assert.AreEqual(0, Alpha(texture, 5, 505), "the bottom left corner is outside the circle clip");
        }

        // Robe pixels deep inside the cloth (x, y from the top left of the 430x508 art).
        [TestCase("Idle", 150, 450)]
        [TestCase("Idle", 120, 430)]
        [TestCase("Idle", 100, 400)]
        [TestCase("Hit", 150, 450)]
        [TestCase("Hit", 120, 430)]
        public void The_base_is_transparent_where_the_robe_is_opaque(string pose, int x, int y)
        {
            var portraitBase = Load($"T_Hud_Portrait_{pose}_Base.png");
            Assert.AreEqual(0, Alpha(portraitBase, x, y), "no white cloth under the tinted robe");
            foreach (var color in Colors)
            {
                var robe = Load($"T_Hud_Portrait_{pose}_Robe_{color}.png");
                Assert.GreaterOrEqual(Alpha(robe, x, y), 250, $"{color} robe covers the pixel");
            }
        }

        // The beard is never part of the robe: the base keeps it and the robe is empty there.
        [TestCase("Idle", 250, 400)]
        [TestCase("Hit", 250, 400)]
        public void The_beard_stays_on_the_base_and_off_the_robe(string pose, int x, int y)
        {
            Assert.AreEqual(255, Alpha(Load($"T_Hud_Portrait_{pose}_Base.png"), x, y));
            Assert.AreEqual(0, Alpha(Load($"T_Hud_Portrait_{pose}_Robe_Blue.png"), x, y));
        }

        [Test]
        public void The_robe_is_hue_shifted_per_colour_and_never_clips_to_white()
        {
            foreach (var color in Colors)
            {
                var robe = Load($"T_Hud_Portrait_Idle_Robe_{color}.png");
                var pixels = robe.GetPixels32();
                var whiteish = 0;
                var opaque = 0;
                foreach (var p in pixels)
                {
                    if (p.a < 250) continue;
                    opaque++;
                    if (p.r > 235 && p.g > 235 && p.b > 235) whiteish++;
                }

                Assert.Greater(opaque, 20000, color + " robe has cloth");
                // Gray is the one palette colour that is near white by design.
                if (color != WizardColor.Gray) Assert.Less(whiteish, opaque / 100, color + " highlights keep their hue");
            }

            var blue = Load("T_Hud_Portrait_Idle_Robe_Blue.png").GetPixel(150, 508 - 1 - 450);
            var red = Load("T_Hud_Portrait_Idle_Robe_Red.png").GetPixel(150, 508 - 1 - 450);
            Assert.Greater(blue.b, blue.r, "blue robe is blue");
            Assert.Greater(red.r, red.b, "red robe is red");
        }
    }
}

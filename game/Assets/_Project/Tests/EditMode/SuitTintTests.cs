using HexFall.Player;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The C# mirror of the PSXLit suit recolor: a lit suit texel keeps the hue of the match color.
    public class SuitTintTests
    {
        private const float Tolerance = 0.0001f;

        private static Color Linear(WizardColor color) => WizardPalette.SuitColor(color).linear;

        [Test]
        public void AtTheReferenceLuminanceTheTintIsTheMatchColorItself()
        {
            var tint = Linear(WizardColor.Blue);
            var result = SuitTint.Recolor(SuitTint.ReferenceLuminance, tint);
            Assert.AreEqual(tint.r, result.r, Tolerance);
            Assert.AreEqual(tint.g, result.g, Tolerance);
            Assert.AreEqual(tint.b, result.b, Tolerance);
        }

        [Test]
        public void ADarkerTexelScalesTheColorDown()
        {
            var tint = Linear(WizardColor.Red);
            var result = SuitTint.Recolor(SuitTint.ReferenceLuminance * 0.5f, tint);
            Assert.AreEqual(tint.r * 0.5f, result.r, Tolerance);
            Assert.AreEqual(tint.g * 0.5f, result.g, Tolerance);
            Assert.AreEqual(tint.b * 0.5f, result.b, Tolerance);
        }

        [Test]
        public void ALitBlueTexelIsNotCompressed()
        {
            // The brightest blue texels of the original suit stay a plain scaling, as before.
            var tint = Linear(WizardColor.Blue);
            var ratio = 0.15f / SuitTint.ReferenceLuminance;
            var result = SuitTint.Recolor(0.15f, tint);
            Assert.AreEqual(tint.b * ratio, result.b, Tolerance);
            Assert.AreEqual(tint.g * ratio, result.g, Tolerance);
        }

        [TestCase(WizardColor.Yellow, TestName = "BrightYellow")]
        [TestCase(WizardColor.Orange, TestName = "BrightOrange")]
        [TestCase(WizardColor.Gray, TestName = "BrightGray")]
        [TestCase(WizardColor.Red, TestName = "BrightRed")]
        [TestCase(WizardColor.Purple, TestName = "BrightPurple")]
        public void HighlightsNeverClipAndKeepTheHueOfTheColor(WizardColor wizardColor)
        {
            var tint = Linear(wizardColor);
            var original = Mathf.Max(tint.r, Mathf.Max(tint.g, tint.b));
            foreach (var luminance in new[] { 0.1f, 0.2f, 0.5f, 1f })
            {
                var result = SuitTint.Recolor(luminance, tint);
                var max = Mathf.Max(result.r, Mathf.Max(result.g, result.b));
                Assert.LessOrEqual(max, 1f + Tolerance, $"{wizardColor} at {luminance}");
                // Channel ratios are those of the palette color: the hue did not shift.
                Assert.AreEqual(tint.r / original, result.r / max, Tolerance, $"{wizardColor} red at {luminance}");
                Assert.AreEqual(tint.g / original, result.g / max, Tolerance, $"{wizardColor} green at {luminance}");
                Assert.AreEqual(tint.b / original, result.b / max, Tolerance, $"{wizardColor} blue at {luminance}");
            }
        }

        [Test]
        public void AYellowHighlightStaysYellowInsteadOfWhite()
        {
            var result = SuitTint.Recolor(0.5f, Linear(WizardColor.Yellow));
            Assert.Less(result.b, 0.3f, "blue channel of a yellow highlight");
        }

        [Test]
        public void BrightnessNeverDecreasesAsTheTexelGetsBrighter()
        {
            var tint = Linear(WizardColor.Orange);
            var previous = -1f;
            for (var luminance = 0f; luminance <= 1f; luminance += 0.01f)
            {
                var result = SuitTint.Recolor(luminance, tint);
                var sum = result.r + result.g + result.b;
                Assert.GreaterOrEqual(sum, previous - Tolerance, $"luminance {luminance}");
                previous = sum;
            }
        }
    }
}

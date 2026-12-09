using HexFall.Player;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class SuitMaskClassifierTests
    {
        [TestCase(35, 60, 150, TestName = "SuitBlue")]
        [TestCase(20, 40, 110, TestName = "ShadedSuitBlue")]
        [TestCase(60, 110, 220, TestName = "LitSuitBlue")]
        [TestCase(45, 55, 170, TestName = "IndigoLeaningSuitBlue")]
        [TestCase(30, 33, 48, TestName = "ShadowedGreyishSuitBlue")]
        [TestCase(70, 74, 88, TestName = "FadedStitchLineOnTheSuit")]
        public void SuitBlueIsFullyMasked(int r, int g, int b)
        {
            Assert.AreEqual(255, SuitMaskClassifier.Mask((byte)r, (byte)g, (byte)b));
        }

        [TestCase(190, 150, 30, TestName = "GoldTrim")]
        [TestCase(210, 150, 100, TestName = "Skin")]
        [TestCase(235, 235, 240, TestName = "WhiteHair")]
        [TestCase(128, 128, 135, TestName = "GreyHair")]
        [TestCase(150, 154, 166, TestName = "BlueTintedHairShadow")]
        [TestCase(70, 40, 20, TestName = "BrownLeather")]
        [TestCase(0, 0, 0, TestName = "Black")]
        [TestCase(0, 200, 200, TestName = "Cyan")]
        [TestCase(150, 50, 200, TestName = "Purple")]
        [TestCase(200, 40, 40, TestName = "Red")]
        public void EverythingElseIsNotMasked(int r, int g, int b)
        {
            Assert.AreEqual(0, SuitMaskClassifier.Mask((byte)r, (byte)g, (byte)b));
        }

        [Test]
        public void VeryDarkBlueIsNotMasked()
        {
            Assert.AreEqual(0, SuitMaskClassifier.Mask(2, 4, 12));
        }

        [Test]
        public void ADesaturatedBlueGetsASoftEdge()
        {
            // Saturation 0.2: between the grey hair and the suit.
            var mask = SuitMaskClassifier.Mask(120, 130, 150);
            Assert.Greater(mask, 0);
            Assert.Less(mask, 255);
        }

        [Test]
        public void MaskGrowsWithSaturation()
        {
            var weaker = SuitMaskClassifier.Mask(115, 125, 160);
            var stronger = SuitMaskClassifier.Mask(100, 120, 160);
            Assert.GreaterOrEqual(stronger, weaker);
        }
    }
}

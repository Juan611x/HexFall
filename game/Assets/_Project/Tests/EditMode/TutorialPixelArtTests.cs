using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The dummy (16x16) and check (11x11) pictures of the card are crisp-edged shapes from the mockup's SVG paths.
    public class TutorialPixelArtTests
    {
        private static Color32 Hex(string html)
        {
            Assert.IsTrue(ColorUtility.TryParseHtmlString(html, out var c));
            return c;
        }

        private static int CellsOf(System.Collections.Generic.IReadOnlyList<TutorialPixelRect> rects, int grid, Color32 color)
        {
            var cells = new bool[grid, grid];
            foreach (var r in rects)
            {
                if (!r.Color.Equals(color)) continue;
                for (var x = r.X; x < r.X + r.Width; x++)
                    for (var y = r.Y; y < r.Y + r.Height; y++) cells[x, y] = true;
            }
            var count = 0;
            foreach (var cell in cells) if (cell) count++;
            return count;
        }

        private static void AssertInside(System.Collections.Generic.IReadOnlyList<TutorialPixelRect> rects, int grid)
        {
            Assert.IsNotEmpty(rects);
            foreach (var r in rects)
            {
                Assert.GreaterOrEqual(r.X, 0);
                Assert.GreaterOrEqual(r.Y, 0);
                Assert.Greater(r.Width, 0);
                Assert.Greater(r.Height, 0);
                Assert.LessOrEqual(r.X + r.Width, grid);
                Assert.LessOrEqual(r.Y + r.Height, grid);
            }
        }

        [Test]
        public void TheDummyFitsItsGridAndUsesTheFourSvgColours()
        {
            AssertInside(TutorialPixelArt.Dummy, TutorialPixelArt.DummyGrid);
            Assert.AreEqual(16, TutorialPixelArt.DummyGrid);
            Assert.AreEqual(26, CellsOf(TutorialPixelArt.Dummy, 16, Hex("#c8a46a")), "head");
            Assert.AreEqual(78, CellsOf(TutorialPixelArt.Dummy, 16, Hex("#8a6a3e")), "body");
            Assert.AreEqual(4, CellsOf(TutorialPixelArt.Dummy, 16, Hex("#ff4d6d")), "target");
            Assert.AreEqual(2, CellsOf(TutorialPixelArt.Dummy, 16, Hex("#5a4426")), "base");
        }

        [Test]
        public void TheDummysTargetIsPaintedAfterTheBodyItSitsOn()
        {
            var order = new System.Collections.Generic.List<Color32>();
            foreach (var r in TutorialPixelArt.Dummy) order.Add(r.Color);
            Assert.Greater(order.FindLastIndex(c => c.Equals(Hex("#ff4d6d"))), order.FindLastIndex(c => c.Equals(Hex("#8a6a3e"))));
        }

        [Test]
        public void TheCheckIsATealTickOnItsGrid()
        {
            AssertInside(TutorialPixelArt.Check, TutorialPixelArt.CheckGrid);
            Assert.AreEqual(11, TutorialPixelArt.CheckGrid);
            Assert.AreEqual(22, CellsOf(TutorialPixelArt.Check, 11, Hex("#5eead4")));
            foreach (var r in TutorialPixelArt.Check) Assert.AreEqual(Hex("#5eead4"), r.Color);
        }

        [Test]
        public void TheCheckHasItsShortArmLowOnTheLeftAndItsLongArmHighOnTheRight()
        {
            var leftTop = int.MaxValue;
            var rightTop = int.MaxValue;
            foreach (var r in TutorialPixelArt.Check)
            {
                if (r.X <= 1) leftTop = Mathf.Min(leftTop, r.Y);
                if (r.X + r.Width >= 10) rightTop = Mathf.Min(rightTop, r.Y);
            }
            Assert.AreEqual(5, leftTop);
            Assert.AreEqual(2, rightTop);
        }
    }
}

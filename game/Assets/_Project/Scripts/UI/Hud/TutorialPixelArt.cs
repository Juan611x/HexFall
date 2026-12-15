using System.Collections.Generic;
using UnityEngine;

namespace HexFall.UI
{
    // One filled rectangle of a pixel-art picture, in grid cells.
    public readonly struct TutorialPixelRect
    {
        public readonly int X;
        public readonly int Y;
        public readonly int Width;
        public readonly int Height;
        public readonly Color32 Color;

        public TutorialPixelRect(int x, int y, int width, int height, Color32 color)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
            Color = color;
        }
    }

    // The two pictures the mockup draws as crisp-edged SVG paths, converted to cell rectangles. Rectangles are
    // painted in order, so later ones sit on top.
    public static class TutorialPixelArt
    {
        public const int DummyGrid = 16;
        public const int CheckGrid = 11;

        private static readonly Color32 Straw = new Color32(0xc8, 0xa4, 0x6a, 0xff);
        private static readonly Color32 Wood = new Color32(0x8a, 0x6a, 0x3e, 0xff);
        private static readonly Color32 Target = new Color32(0xff, 0x4d, 0x6d, 0xff);
        private static readonly Color32 Base = new Color32(0x5a, 0x44, 0x26, 0xff);
        private static readonly Color32 Teal = new Color32(0x5e, 0xea, 0xd4, 0xff);

        // The training dummy: a straw head, a wooden body with arms, a red target and a foot.
        public static IReadOnlyList<TutorialPixelRect> Dummy { get; } = new[]
        {
            new TutorialPixelRect(6, 1, 4, 1, Straw),
            new TutorialPixelRect(5, 2, 6, 3, Straw),
            new TutorialPixelRect(6, 5, 4, 1, Straw),
            new TutorialPixelRect(4, 6, 8, 1, Wood),
            new TutorialPixelRect(2, 7, 12, 2, Wood),
            new TutorialPixelRect(4, 9, 8, 5, Wood),
            new TutorialPixelRect(5, 14, 6, 1, Wood),
            new TutorialPixelRect(7, 9, 2, 2, Target),
            new TutorialPixelRect(7, 15, 2, 1, Base),
        };

        // The completion tick, one column strip per cell column.
        public static IReadOnlyList<TutorialPixelRect> Check { get; } = new[]
        {
            new TutorialPixelRect(1, 5, 1, 2, Teal),
            new TutorialPixelRect(2, 5, 1, 3, Teal),
            new TutorialPixelRect(3, 6, 1, 3, Teal),
            new TutorialPixelRect(4, 7, 1, 2, Teal),
            new TutorialPixelRect(5, 6, 1, 2, Teal),
            new TutorialPixelRect(6, 5, 1, 2, Teal),
            new TutorialPixelRect(7, 4, 1, 2, Teal),
            new TutorialPixelRect(8, 3, 1, 2, Teal),
            new TutorialPixelRect(9, 2, 1, 2, Teal),
            new TutorialPixelRect(10, 2, 1, 2, Teal),
        };
    }
}

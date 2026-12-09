using System;
using UnityEngine;

namespace HexFall.Player
{
    // The suit tint of each wizard color. Blue matches the original Quaternius suit.
    public static class WizardPalette
    {
        public static Color SuitColor(WizardColor color)
        {
            switch (color)
            {
                case WizardColor.Blue: return Rgb(46, 98, 214);
                case WizardColor.Orange: return Rgb(240, 120, 20);
                case WizardColor.Purple: return Rgb(140, 60, 200);
                case WizardColor.Gray: return Rgb(150, 150, 155);
                case WizardColor.Red: return Rgb(210, 36, 40);
                case WizardColor.Yellow: return Rgb(255, 225, 40);
                default: throw new ArgumentOutOfRangeException(nameof(color), color, null);
            }
        }

        private static Color Rgb(byte r, byte g, byte b) => new Color32(r, g, b, 255);
    }
}

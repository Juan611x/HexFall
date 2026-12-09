using System;
using UnityEngine;

namespace HexFall.Player
{
    // The suit tint of each wizard color. Blue is the average color of the original Quaternius suit, so it renders as the unmodified model.
    public static class WizardPalette
    {
        public static Color SuitColor(WizardColor color)
        {
            switch (color)
            {
                case WizardColor.Blue: return Rgb(32, 43, 76);
                case WizardColor.Orange: return Rgb(240, 120, 20);
                case WizardColor.Purple: return Rgb(140, 60, 200);
                case WizardColor.Gray: return Rgb(170, 170, 175);
                case WizardColor.Red: return Rgb(210, 36, 40);
                case WizardColor.Yellow: return Rgb(255, 225, 40);
                default: throw new ArgumentOutOfRangeException(nameof(color), color, null);
            }
        }

        private static Color Rgb(byte r, byte g, byte b) => new Color32(r, g, b, 255);
    }
}

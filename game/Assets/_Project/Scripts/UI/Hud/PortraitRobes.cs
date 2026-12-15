using UnityEngine;

namespace HexFall.UI
{
    // Which baked robe skin the HUD portrait wears for a suit color. The robe art is baked once per wizard color and
    // pose (T_Hud_Portrait_<Pose>_Robe_<Name>.png, USS class hud-player__portrait-robe--<name>), so the view swaps a
    // class instead of tinting. The UI assembly cannot see WizardColor, so the palette colors are mirrored here and a
    // test pins them to WizardPalette. A color outside the palette (white before any color is chosen, or a future
    // color without art) falls back to the nearest palette skin by RGB distance, so the portrait is never blank.
    internal static class PortraitRobes
    {
        public const string ClassPrefix = "hud-player__portrait-robe--";

        // Same order as the WizardColor enum.
        internal static readonly string[] Names = { "blue", "orange", "purple", "gray", "red", "yellow" };

        private static readonly Color32[] References =
        {
            new Color32(32, 43, 76, 255),
            new Color32(240, 120, 20, 255),
            new Color32(140, 60, 200, 255),
            new Color32(170, 170, 175, 255),
            new Color32(210, 36, 40, 255),
            new Color32(255, 225, 40, 255),
        };

        internal static Color32 Reference(string name) => References[System.Array.IndexOf(Names, name)];

        // The palette skin closest to the color; an exact palette color always picks its own skin.
        internal static string NearestName(Color tint)
        {
            var best = 0;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < References.Length; i++)
            {
                var reference = (Color)References[i];
                var dr = reference.r - tint.r;
                var dg = reference.g - tint.g;
                var db = reference.b - tint.b;
                var distance = dr * dr + dg * dg + db * db;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            return Names[best];
        }

        internal static string ClassFor(Color tint) => ClassPrefix + NearestName(tint);
    }
}

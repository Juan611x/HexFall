using UnityEngine;

namespace HexFall.UI
{
    // What the player side needs from the HUD to show the spell ring around the crosshair (PlayerHud implements it).
    public interface ISpellRingView
    {
        void SetSpellRing(SpellRingState state, Color color);

        // The glyph of the active spell inside the spell indicator; null (the Base spell) shows the arcane default.
        void SetSpellGlyph(Texture2D glyph);
    }
}

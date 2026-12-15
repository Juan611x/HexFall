using UnityEngine;

namespace HexFall.UI
{
    // What the player side needs from the HUD to dress the wizard portrait (PlayerHud implements it).
    public interface IPortraitView
    {
        // The suit color the portrait's robe and hat wear: the baked robe skin of the nearest palette color is shown
        // (white, the default before a color is chosen, shows the plain gray robe).
        void SetPortraitColor(Color tint);
    }
}

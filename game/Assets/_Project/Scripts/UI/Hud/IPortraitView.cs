using UnityEngine;

namespace HexFall.UI
{
    // What the player side needs from the HUD to dress the wizard portrait (PlayerHud implements it).
    public interface IPortraitView
    {
        // The suit color the portrait's robe and hat are tinted with; white leaves the robe art untinted.
        void SetPortraitColor(Color tint);
    }
}

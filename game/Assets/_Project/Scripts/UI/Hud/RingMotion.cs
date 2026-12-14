using System.Collections.Generic;
using UnityEngine;
using UIE = UnityEngine.UIElements;

namespace HexFall.UI
{
    // The resting look (from Hud.uss) the ring motion animates around; a test keeps it in step with the USS.
    internal static class RingMotion
    {
        public const float PortraitRestScale = 1.265f;

        // Scales every layer to restScale * multiplier (each keeps its own transform-origin, so they stay aligned).
        // At rest (multiplier 1) the inline styles are cleared once so the USS values apply exactly, then idle
        // frames write nothing. `applied` carries whether inline styles are currently set.
        public static void ApplyScale(IReadOnlyList<UIE.VisualElement> layers, float restScale, float multiplier, ref bool applied)
        {
            var resting = multiplier == 1f;
            if (resting && !applied) return;
            applied = !resting;
            foreach (var layer in layers)
            {
                if (layer == null) continue;
                layer.style.scale = resting
                    ? UIE.StyleKeyword.Null
                    : new UIE.StyleScale(new UIE.Scale(new Vector3(restScale * multiplier, restScale * multiplier, 1f)));
            }
        }
    }
}

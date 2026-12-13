using UnityEngine;
using UnityEngine.UIElements;

namespace HexFall.UI
{
    // Controller of the HUD's player cluster. The skin (portrait frame, health bar, shield icons) is USS art
    // declared in Hud.uxml; this element only drives it: the width of the health fill mask and one icon per shield
    // charge. Children are found by name on first use, so a missing part is skipped instead of throwing.
    [UxmlElement]
    public partial class InkPlayerHudElement : VisualElement
    {
        private const string MaskName = "player-health-fill-mask";
        private const string ShieldsName = "player-shields";
        private const string ShieldClass = "hud-player__shield";
        private const string IntactClass = "hud-player__shield--intact";
        private const string SpentClass = "hud-player__shield--spent";

        private VisualElement _mask;
        private VisualElement _shields;

        public InkPlayerHudElement()
        {
            pickingMode = PickingMode.Ignore;
        }

        public void SetStatus(float healthFraction, SealState[] seals)
        {
            _mask ??= this.Q(MaskName);
            _shields ??= this.Q(ShieldsName);

            if (_mask != null) _mask.style.width = Length.Percent(Mathf.Clamp01(healthFraction) * 100f);
            if (_shields != null) ShowSeals(seals ?? new SealState[0]);
        }

        private void ShowSeals(SealState[] seals)
        {
            while (_shields.childCount < seals.Length)
            {
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList(ShieldClass);
                _shields.Add(icon);
            }
            while (_shields.childCount > seals.Length) _shields.RemoveAt(_shields.childCount - 1);

            for (var i = 0; i < seals.Length; i++)
            {
                var intact = seals[i] == SealState.Intact;
                _shields[i].EnableInClassList(IntactClass, intact);
                _shields[i].EnableInClassList(SpentClass, !intact);
            }
        }
    }
}

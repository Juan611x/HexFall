using UnityEngine;
using UnityEngine.UIElements;

namespace HexFall.UI
{
    // Controller of the HUD's player cluster. The skin (portrait frame, health bar, shield icons) is USS art
    // declared in Hud.uxml; this element only drives it: the width of the health fill mask, one icon per shield
    // charge and the portrait pose and tint. Children are found by name on first use, so a missing part is skipped instead of throwing.
    [UxmlElement]
    public partial class InkPlayerHudElement : VisualElement
    {
        private const string MaskName = "player-health-fill-mask";
        private const string ShieldsName = "player-shields";
        private const string ShieldClass = "hud-player__shield";
        private const string IntactClass = "hud-player__shield--intact";
        private const string SpentClass = "hud-player__shield--spent";
        private const string RobeName = "player-portrait-robe";
        private const string HitClass = "hud-player--hit";
        private const string PortraitHighlightName = "player-portrait-highlight";
        private static readonly string[] PulseLayerNames =
        {
            "player-portrait-shadow", "player-portrait-backdrop", "player-portrait-inner-shadow", "player-portrait-frame",
            PortraitHighlightName, "player-portrait-base", RobeName,
        };

        private VisualElement _mask;
        private VisualElement _shields;
        private VisualElement _robe;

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

        // The hit pose is a USS class that swaps the layers' art; the suit tint multiplies the grayscale robe layer.
        public void SetPortrait(PortraitPose pose, Color tint)
        {
            _robe ??= this.Q(RobeName);

            EnableInClassList(HitClass, pose == PortraitPose.Hit);
            if (_robe != null) _robe.style.unityBackgroundImageTintColor = tint;
        }

        // The portrait ring's bounce: every portrait layer grows by scaleMultiplier over its USS resting scale (each keeps
        // its own transform-origin, so they stay aligned) and the highlight brightens toward full opacity by flash.
        // At rest (1, 0) the inline styles are cleared so the USS values apply exactly.
        public void SetPulse(float scaleMultiplier, float flash)
        {
            var resting = scaleMultiplier == 1f && flash == 0f;
            foreach (var name in PulseLayerNames)
            {
                var layer = this.Q(name);
                if (layer == null) continue;
                layer.style.scale = resting
                    ? StyleKeyword.Null
                    : new StyleScale(new Scale(new Vector3(RingMotion.PortraitRestScale * scaleMultiplier, RingMotion.PortraitRestScale * scaleMultiplier, 1f)));
            }

            var highlight = this.Q(PortraitHighlightName);
            if (highlight != null) highlight.style.opacity = resting ? StyleKeyword.Null : RingMotion.Flashed(flash);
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

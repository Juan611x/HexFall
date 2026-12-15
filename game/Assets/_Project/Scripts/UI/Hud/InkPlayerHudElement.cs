using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace HexFall.UI
{
    // Controller of the HUD's player cluster. The skin (portrait frame, health bar, shield icons) is USS art
    // declared in Hud.uxml; this element only drives it: the width of the health fill mask, one icon per shield
    // charge and the portrait pose and robe skin. Children are found by name on first use, so a missing part is skipped instead of throwing.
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
        private static readonly string[] PulseLayerNames =
        {
            "player-portrait-shadow", "player-portrait-backdrop", "player-portrait-inner-shadow", "player-portrait-frame",
            "player-portrait-base", RobeName,
        };

        private VisualElement _mask;
        private VisualElement _shields;
        private VisualElement _robe;
        private string _robeSkin;
        private VisualElement[] _pulseLayers;
        private bool _pulseApplied;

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

        // The hit pose is a USS class that swaps the layers' art. The robe is baked per wizard color, so the suit color
        // picks a skin class on the robe layer (nearest palette color for one outside the palette), never a tint.
        public void SetPortrait(PortraitPose pose, Color suitColor)
        {
            _robe ??= this.Q(RobeName);

            EnableInClassList(HitClass, pose == PortraitPose.Hit);
            if (_robe == null) return;
            var skin = PortraitRobes.ClassFor(suitColor);
            if (_robeSkin == skin) return;
            if (_robeSkin != null) _robe.RemoveFromClassList(_robeSkin);
            foreach (var name in PortraitRobes.Names) _robe.RemoveFromClassList(PortraitRobes.ClassPrefix + name);
            _robe.AddToClassList(skin);
            _robeSkin = skin;
        }

        // The portrait ring's bounce: every portrait layer grows by scaleMultiplier over its USS resting scale. At rest
        // (1) the inline styles are cleared once and idle frames write nothing.
        public void SetPulse(float scaleMultiplier)
        {
            _pulseLayers ??= FindPulseLayers();
            RingMotion.ApplyScale(_pulseLayers, RingMotion.PortraitRestScale, scaleMultiplier, ref _pulseApplied);
        }

        private VisualElement[] FindPulseLayers()
        {
            var found = new List<VisualElement>(PulseLayerNames.Length);
            foreach (var name in PulseLayerNames)
            {
                var layer = this.Q(name);
                if (layer != null) found.Add(layer);
            }
            return found.ToArray();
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

using HexFall.Player.Spells;
using HexFall.UI;
using UnityEngine;

namespace HexFall.Player
{
    // Pushes the spell ring (cooldown, charge, channel) to the HUD every frame. The ring is a per-frame visual
    // that drains and fills continuously, so it polls the action machine instead of following events.
    [RequireComponent(typeof(PlayerCombat))]
    public class SpellRingHud : MonoBehaviour
    {
        // Ring colour of the default Base spell (it has no SpellDefinition of its own).
        internal static readonly Color BaseColor = new Color(0.369f, 0.922f, 0.831f, 1f);

        private PlayerCombat _combat;
        private ISpellRingView _view;
        private Texture2D _glyph;
        private bool _glyphPushed;

        // Finds the HUD to bind; the default looks the PlayerHud up in the scene. A test seam.
        internal System.Func<ISpellRingView> ViewFinder;

        // While no HUD is bound (it may be created after the wizard), look again every few frames.
        private const int RetryEveryFrames = 15;
        private int _unboundFrames;

        private void Start() => TryBind();

        private void Update()
        {
            if (_view == null && _unboundFrames++ % RetryEveryFrames == 0) TryBind();
            Refresh();
        }

        private void TryBind()
        {
            if (_view != null) return;
            var found = ViewFinder != null ? ViewFinder() : FindAnyObjectByType<PlayerHud>();
            if (found != null) Bind(found);
        }

        // Points the adapter at a HUD (null for none) and shows the current ring on it at once.
        internal void Bind(ISpellRingView view)
        {
            _view = view;
            _glyphPushed = false;
            Refresh();
        }

        internal void Refresh()
        {
            if (_view == null) return;
            if (_combat == null) _combat = GetComponent<PlayerCombat>();
            if (_combat == null || _combat.Machine == null) return;
            var ring = _combat.Machine.SpellRing(_combat.Now);
            _view.SetSpellRing(ring, ColorFor(_combat.ActiveSpell, ring));

            // The glyph only changes when the spell does, so push it on bind and on a swap, not every frame.
            var glyph = _combat.ActiveSpell != null ? _combat.ActiveSpell.HudGlyph : null;
            if (_glyphPushed && glyph == _glyph) return;
            _view.SetSpellGlyph(glyph);
            _glyph = glyph;
            _glyphPushed = true;
        }

        // The spell colour; while charging, the colour the charge has blended to (the same as the bolt and the orb).
        internal static Color ColorFor(SpellDefinition spell, SpellRingState ring)
        {
            if (spell == null) return BaseColor;
            if (ring.Mode != SpellRingMode.Charging) return spell.Color;
            var look = spell.LookAtCharge(ring.Fraction).Color;
            return new Color(look.R, look.G, look.B, spell.Color.a);
        }
    }
}

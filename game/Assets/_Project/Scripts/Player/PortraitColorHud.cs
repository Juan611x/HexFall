using HexFall.UI;
using UnityEngine;

namespace HexFall.Player
{
    // Pushes the wizard's suit color to the HUD portrait. The color is set after spawn (NetworkWizardColor), so it
    // polls the suit and pushes only when it differs from the last value shown.
    [RequireComponent(typeof(WizardSuit))]
    public class PortraitColorHud : MonoBehaviour
    {
        private WizardSuit _suit;
        private IPortraitView _view;
        private WizardColor _shown;
        private bool _pushed;

        // Finds the HUD to bind; the default looks the PlayerHud up in the scene. A test seam.
        internal System.Func<IPortraitView> ViewFinder;

        // While no HUD is bound (it may be created after the wizard), look again every few frames.
        private const int RetryEveryFrames = 15;
        private int _unboundFrames;

        private void Start() => TryBind();

        private void Update()
        {
            if (!IsBound && _unboundFrames++ % RetryEveryFrames == 0) TryBind();
            Refresh();
        }

        // A destroyed HUD (a scene reload) counts as unbound; the interface hides Unity's null check.
        private bool IsBound => _view != null && !(_view is Object o && o == null);

        private void TryBind()
        {
            if (IsBound) return;
            var found = ViewFinder != null ? ViewFinder() : FindAnyObjectByType<PlayerHud>();
            if (found != null) Bind(found);
        }

        // Points the adapter at a HUD (null for none) and shows the current suit color on it at once.
        internal void Bind(IPortraitView view)
        {
            _view = view;
            _pushed = false;
            Refresh();
        }

        internal void Refresh()
        {
            if (!IsBound) return;
            if (_suit == null) _suit = GetComponent<WizardSuit>();
            if (_suit == null) return;
            if (_pushed && _suit.Color == _shown) return;
            _view.SetPortraitColor(WizardPalette.SuitColor(_suit.Color));
            _shown = _suit.Color;
            _pushed = true;
        }
    }
}

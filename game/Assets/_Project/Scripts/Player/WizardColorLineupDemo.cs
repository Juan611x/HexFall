using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HexFall.Player
{
    // Sandbox helper: pressing the reassign key deals the six wizards of the lineup a fresh set of unique colors,
    // exactly as a match of six players would receive them.
    public sealed class WizardColorLineupDemo : MonoBehaviour
    {
        public const string DefaultReassignBinding = "<Keyboard>/r";

        [SerializeField] private WizardSuit[] _wizards = new WizardSuit[0];
        [SerializeField] private InputAction _reassign = new InputAction("Reassign", InputActionType.Button, DefaultReassignBinding);

        public WizardSuit[] Wizards => _wizards;

        public string ReassignBinding => _reassign.bindings.Count > 0 ? _reassign.bindings[0].path : null;

        private void OnEnable()
        {
            _reassign.performed += OnReassign;
            _reassign.Enable();
        }

        private void OnDisable()
        {
            _reassign.performed -= OnReassign;
            _reassign.Disable();
        }

        private void OnReassign(InputAction.CallbackContext _)
        {
            var colors = Reassign(new System.Random());
            Debug.Log("Wizard colors: " + string.Join(", ", colors.Select((c, i) => $"{_wizards.Where(w => w != null).ElementAt(i).name}={c}")));
        }

        // Deals the wizards a distinct color each, exactly as a match would, and returns the colors in wizard order.
        // Missing (null) entries are skipped; a lineup can only hold as many wizards as there are colors, so any
        // beyond the first ones are left as they are, with one warning.
        public WizardColor[] Reassign(System.Random random)
        {
            var wizards = _wizards.Where(w => w != null).ToArray();
            if (wizards.Length > WizardColorAssigner.MaxPlayers)
            {
                Debug.LogWarning($"Wizard lineup has {wizards.Length} wizards but only {WizardColorAssigner.MaxPlayers} colors: coloring the first {WizardColorAssigner.MaxPlayers}.");
                wizards = wizards.Take(WizardColorAssigner.MaxPlayers).ToArray();
            }

            var colors = new WizardColorAssigner(random).AssignMatch(wizards.Length);
            for (var i = 0; i < wizards.Length; i++)
                wizards[i].Color = colors[i];

            return colors;
        }

        public void SetWizards(WizardSuit[] wizards) => _wizards = wizards;
    }
}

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

        private void OnReassign(InputAction.CallbackContext _) => Reassign(new System.Random());

        // Deals every wizard a distinct color and returns them in wizard order.
        public WizardColor[] Reassign(System.Random random)
        {
            var colors = new WizardColorAssigner(random).AssignMatch(_wizards.Length);
            for (var i = 0; i < _wizards.Length; i++)
                _wizards[i].Color = colors[i];

            Debug.Log("Wizard colors: " + string.Join(", ", _wizards.Select((w, i) => $"{w.name}={colors[i]}")));
            return colors;
        }

        public void SetWizards(WizardSuit[] wizards) => _wizards = wizards;
    }
}

using System;
using System.Collections.Generic;
using HexFall.Player.Spells;
using HexFall.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HexFall.Player
{
    // The wizard's side of spell pickups. Owns the loadout (the Base spell is the spell PlayerCombat starts
    // with, and it is swapped like any other), applies swaps through PlayerCombat.SetSpell and receives the Interact action from PlayerInput
    // (Send Messages). Pickups in reach register here; the nearest one that holds a different spell is the
    // Interact target, and Prompt says so for the HUD.
    public class SpellInteractor : MonoBehaviour
    {
        private PlayerCombat _combat;
        private SpellLoadout<SpellDefinition> _loadout;
        private readonly List<SpellPickup> _inReach = new List<SpellPickup>();
        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<SpellPickup> _candidates = new List<SpellPickup>();
        private bool _disabled;

        // Set by the networked game; null offline.
        public ISpellInteractRelay Relay { get; set; }

        // The "E" prompt: visible while a pickup that needs Interact is in reach, with the spell it holds.
        public InteractPrompt Prompt { get; private set; }

        // Raised only when Prompt changes: a pickup needing Interact enters or leaves reach, the nearest
        // one changes, or a swap changes what the target holds.
        public event Action<InteractPrompt> PromptChanged;

        private void Awake()
        {
            _combat = GetComponent<PlayerCombat>();
            EnsureLoadout();
        }

        private void Update() => Refresh();

        // Disabled, the interactor offers and swaps nothing, but it remembers what is in reach so that
        // enabling it again picks up where it left off.
        private void OnDisable()
        {
            _disabled = true;
            Refresh();
        }

        private void OnEnable()
        {
            _disabled = false;
            foreach (var pickup in _inReach.ToArray()) Reach(pickup);
            Refresh();
        }

        // Interact input (Send Messages): only the press counts.
        public void OnInteract(InputValue value)
        {
            if (value.isPressed && !LocalInputGate.Blocked) Interact();
        }

        // A pickup was touched: it only registers in reach (the prompt shows); swapping waits for Interact.
        internal void Reach(SpellPickup pickup)
        {
            if (pickup == null || pickup.Consumed) return;
            if (_disabled)
            {
                if (!_inReach.Contains(pickup)) _inReach.Add(pickup);
                return;
            }
            if (!EnsureLoadout()) return;
            if (!_inReach.Contains(pickup)) _inReach.Add(pickup);
            Refresh();
        }

        internal void Leave(SpellPickup pickup)
        {
            _inReach.Remove(pickup);
            Refresh();
        }

        // Swaps with the nearest pickup in reach: the held spell is left in that pickup. False when there is none.
        public bool Interact()
        {
            if (_disabled) return false;
            Refresh();
            var target = Target();
            if (target == null) return false;
            // A networked owner asks the server; the held spell comes back from it.
            if (Relay != null && Relay.Relaying)
            {
                Relay.InteractWith(target);
                return true;
            }
            var dropped = _loadout.Swap(target.Spell);
            _combat.SetSpell(_loadout.Current);
            target.Hold(dropped);
            Refresh();
            return true;
        }

        // Recomputes the target and the prompt (the nearest pickup changes as the wizard moves).
        internal void Refresh()
        {
            var target = Target();
            var next = target != null ? new InteractPrompt(target.Spell) : InteractPrompt.Hidden;
            if (next.Equals(Prompt)) return;
            Prompt = next;
            PromptChanged?.Invoke(next);
        }

        // The nearest pickup that is still there and holds a spell other than the held one.
        private SpellPickup Target()
        {
            if (_disabled || !EnsureLoadout()) return null;
            _points.Clear();
            _candidates.Clear();
            foreach (var pickup in _inReach)
            {
                if (pickup == null || pickup.Consumed || !pickup.gameObject.activeInHierarchy) continue;
                if (pickup.Spell == null || ReferenceEquals(pickup.Spell, _loadout.Current)) continue;
                _candidates.Add(pickup);
                _points.Add(pickup.transform.position);
            }
            var index = PickupTargeting.Nearest(transform.position, _points);
            return index < 0 ? null : _candidates[index];
        }

        // The Base spell is whatever PlayerCombat starts with (latched at Awake); without one there is no
        // loadout. Whatever PlayerCombat holds now is the held spell, even when something else set it.
        private bool EnsureLoadout()
        {
            if (_combat == null) _combat = GetComponent<PlayerCombat>();
            if (_combat == null) return false;
            if (_loadout == null)
            {
                if (_combat.ActiveSpell == null) return false;
                _loadout = new SpellLoadout<SpellDefinition>(_combat.ActiveSpell);
            }
            _loadout.Sync(_combat.ActiveSpell);
            return true;
        }
    }
}

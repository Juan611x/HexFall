using System;

namespace HexFall.Player.Spells
{
    public enum OfferOutcome
    {
        // Nothing to do: no spell offered, or the one already held.
        None,
        // A different spell: taking it is the player's choice (Interact) and leaves the held one behind.
        NeedsInteract,
    }

    // Which spell the wizard holds. The Base spell is the one the wizard starts with and is a spell like any
    // other: whichever spell is held is left behind when another one replaces it. Generic over the spell reference so the rule stays pure
    // (the game uses SpellDefinition).
    public sealed class SpellLoadout<T> where T : class
    {
        public SpellLoadout(T baseSpell)
        {
            Base = baseSpell ?? throw new ArgumentNullException(nameof(baseSpell));
            Current = baseSpell;
        }

        public T Base { get; }

        public T Current { get; private set; }

        public bool HoldsBase => ReferenceEquals(Current, Base);

        // A pickup holding this spell was reached. Touching never swaps: a different spell waits for Interact.
        public OfferOutcome Offer(T spell) =>
            spell == null || ReferenceEquals(spell, Current) ? OfferOutcome.None : OfferOutcome.NeedsInteract;

        // The held spell was changed by something else (PlayerCombat.SetSpell): follow it. Base stays the
        // original Base, and nothing means Base.
        public void Sync(T spell) => Current = spell ?? Base;

        // Interact on a pickup: holds the spell and returns the one that was held, to leave on the ground.
        // Null when nothing is dropped (a null or already-held spell changes nothing).
        public T Swap(T spell)
        {
            if (spell == null || ReferenceEquals(spell, Current)) return null;
            var dropped = Current;
            Current = spell;
            return dropped;
        }
    }
}

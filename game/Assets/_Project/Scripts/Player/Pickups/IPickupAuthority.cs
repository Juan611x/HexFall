using UnityEngine;

namespace HexFall.Player
{
    // Who decides that a pickup was taken. Offline nobody does and the pickup decides for itself; in a networked
    // match the server does, and this seam hands a touch to it instead of applying the pickup locally.
    public interface IPickupAuthority
    {
        // True while the network, not the pickup, decides who takes it (a pickup then ignores its own respawn
        // timer and effect, and shows what the server says).
        bool Governs { get; }

        // A body touched the pickup's trigger. The authority decides what happens; the pickup does nothing.
        void Touched(Pickup pickup, GameObject collector);
    }

    // The same seam for the swap-on-Interact spell pickups: the owner of a networked wizard asks the server
    // instead of swapping locally.
    public interface ISpellInteractRelay
    {
        // True while Interact must be relayed (a spawned owner); false leaves SpellInteractor fully offline.
        bool Relaying { get; }

        // The wizard pressed Interact with this pickup as its target.
        void InteractWith(SpellPickup pickup);
    }
}

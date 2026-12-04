using HexFall.Player.Spells;
using UnityEngine;

namespace HexFall.Player
{
    // The seam a networked game uses to take over PlayerCombat. While Relaying, a shot, a channel and a parry
    // are reported here (to the server) instead of dealing damage locally; PlayerCombat keeps the casting
    // animation, sounds and the cosmetic bolt and beam of its own cast. Offline there is no relay.
    public interface ICombatRelay
    {
        // True while casts must be relayed (a spawned owner); false leaves PlayerCombat fully offline.
        bool Relaying { get; }

        // A shot left the staff. `cosmetic` is the bolt PlayerCombat launched for it (cancel or cut it later).
        // Returns the id the cast was given. `direction` is a unit vector.
        ushort ShotFired(SpellDefinition spell, Vector3 origin, Vector3 direction, float charge, int shotIndex, Bolt cosmetic);

        // A channel began; origin and aimPoint are where the beam starts and where the crosshair points.
        void ChannelStarted(SpellDefinition spell, Vector3 origin, Vector3 aimPoint);

        // A charge began (a charged spell is held); the server bounds the charge of the shot by how long it lasts.
        void ChargeStarted();

        // The channel ended, whatever the reason.
        void ChannelEnded();

        // The shield was raised.
        void ParryPressed();
    }
}

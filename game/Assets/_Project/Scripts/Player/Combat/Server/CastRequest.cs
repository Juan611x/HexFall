using UnityEngine;

namespace HexFall.Player.Server
{
    // What a client asks the server to cast: the spell it holds, where the cast starts, the aim direction
    // (unit length) and the charge it reached (0..1).
    public readonly struct CastRequest
    {
        public readonly SpellId Spell;
        public readonly Vector3 Origin;
        public readonly Vector3 Direction;
        public readonly float Charge;

        public CastRequest(SpellId spell, Vector3 origin, Vector3 direction, float charge)
        {
            Spell = spell;
            Origin = origin;
            Direction = direction;
            Charge = charge;
        }
    }
}

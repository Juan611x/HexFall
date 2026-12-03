using UnityEngine;

namespace HexFall.Player.Server
{
    // A resolved hit as it goes on the wire: ids and numbers only, no GameObject or ScriptableObject
    // (HitInfo keeps those for the offline game). Damage is what the target actually took after the shield.
    public readonly struct HitRecord
    {
        // Target of a hit on something that is not a combatant (a wall, the floor): there is nobody to hurt.
        public const ulong World = ulong.MaxValue;

        public readonly ulong Attacker;
        public readonly ulong Target;
        public readonly SpellId Spell;
        public readonly int Damage;
        public readonly Vector3 Point;
        public readonly Vector3 Normal;
        public readonly ParryGrade Result;

        public HitRecord(ulong attacker, ulong target, SpellId spell, int damage, Vector3 point, Vector3 normal, ParryGrade result)
        {
            Attacker = attacker;
            Target = target;
            Spell = spell;
            Damage = damage;
            Point = point;
            Normal = normal;
            Result = result;
        }

        public bool HitsWorld => Target == World;

        public static HitRecord From(ulong attacker, ulong target, SpellId spell, HitOutcome outcome, Vector3 point, Vector3 normal) =>
            new HitRecord(attacker, target, spell, outcome.Taken, point, normal, outcome.Grade);
    }
}

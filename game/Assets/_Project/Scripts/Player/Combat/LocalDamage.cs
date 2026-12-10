using UnityEngine;

namespace HexFall.Player
{
    // What the local player's own hit did to them, for screen-side feedback (camera shake, indicators).
    // Taken is what got through the shield (0 for a fully absorbed hit, which is still reported so feedback
    // can react to the grade). Origin is where the hit came from in the world: the attacker's position, or
    // the hit point when the attacker is unknown.
    public readonly struct LocalDamage
    {
        public readonly int Taken;
        public readonly ParryGrade Grade;
        public readonly Vector3 Origin;
        public readonly int MaxHealth;

        public LocalDamage(int taken, ParryGrade grade, Vector3 origin, int maxHealth)
        {
            Taken = taken;
            Grade = grade;
            Origin = origin;
            MaxHealth = maxHealth;
        }

        // The attacker's position when there is an attacker, otherwise where the hit landed.
        public static Vector3 OriginOf(HitInfo hit) => hit.Source != null ? hit.Source.transform.position : hit.Point;
    }
}

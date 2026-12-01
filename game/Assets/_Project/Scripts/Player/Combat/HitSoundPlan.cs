using HexFall.Player.Spells;
using UnityEngine;

namespace HexFall.Player
{
    // Which sound a projectile hit makes: the spell's enemy clip on a damageable target, its surface clip
    // on the world, else the bolt's own impact clip at the bolt's own volume.
    public static class HitSoundPlan
    {
        public static (AudioClip clip, float volume) Select(bool damageable, SpellDefinition.SpellEffects effects,
            AudioClip fallbackClip, float fallbackVolume)
        {
            var clip = damageable ? effects.enemyHitClip : effects.surfaceHitClip;
            return clip != null ? (clip, effects.hitVolume) : (fallbackClip, fallbackVolume);
        }
    }
}

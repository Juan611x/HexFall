using System.Collections.Generic;
using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // Which hit sound a spell plays: its enemy clip on a damageable target, its surface clip on the world,
    // and the bolt's own impact clip whenever the spell has no clip for that kind of hit.
    public class HitSoundPlanTests
    {
        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private AudioClip NewClip(string name)
        {
            var clip = AudioClip.Create(name, 480, 1, 48000, false);
            _made.Add(clip);
            return clip;
        }

        [Test]
        public void ADamageableTargetPlaysTheEnemyHitClipAtTheSpellVolume()
        {
            var enemy = NewClip("enemy");
            var effects = new SpellDefinition.SpellEffects { enemyHitClip = enemy, surfaceHitClip = NewClip("surface"), hitVolume = 0.6f };

            var plan = HitSoundPlan.Select(true, effects, NewClip("fallback"), 0.9f);

            Assert.AreSame(enemy, plan.clip);
            Assert.AreEqual(0.6f, plan.volume, 0.0001f);
        }

        [Test]
        public void TheWorldPlaysTheSurfaceHitClipAtTheSpellVolume()
        {
            var surface = NewClip("surface");
            var effects = new SpellDefinition.SpellEffects { enemyHitClip = NewClip("enemy"), surfaceHitClip = surface, hitVolume = 0.4f };

            var plan = HitSoundPlan.Select(false, effects, NewClip("fallback"), 0.9f);

            Assert.AreSame(surface, plan.clip);
            Assert.AreEqual(0.4f, plan.volume, 0.0001f);
        }

        [Test]
        public void ASpellWithoutAnEnemyClipFallsBackToTheBoltsImpactClipAndVolume()
        {
            var fallback = NewClip("fallback");
            var effects = new SpellDefinition.SpellEffects { surfaceHitClip = NewClip("surface"), hitVolume = 0.4f };

            var plan = HitSoundPlan.Select(true, effects, fallback, 0.9f);

            Assert.AreSame(fallback, plan.clip);
            Assert.AreEqual(0.9f, plan.volume, 0.0001f, "the fallback keeps its own volume, not the spell's");
        }

        [Test]
        public void ASpellWithoutASurfaceClipFallsBackToTheBoltsImpactClipAndVolume()
        {
            var fallback = NewClip("fallback");
            var effects = new SpellDefinition.SpellEffects { enemyHitClip = NewClip("enemy"), hitVolume = 0.4f };

            var plan = HitSoundPlan.Select(false, effects, fallback, 0.9f);

            Assert.AreSame(fallback, plan.clip);
            Assert.AreEqual(0.9f, plan.volume, 0.0001f);
        }

        [Test]
        public void ASpellWithNoHitClipsAtAllUsesTheFallbackForBothKindsOfHit()
        {
            var fallback = NewClip("fallback");

            Assert.AreSame(fallback, HitSoundPlan.Select(true, default, fallback, 0.5f).clip);
            Assert.AreSame(fallback, HitSoundPlan.Select(false, default, fallback, 0.5f).clip);
        }

        [Test]
        public void NoSpellClipAndNoFallbackMeansNoSound()
        {
            Assert.IsNull(HitSoundPlan.Select(true, default, null, 0.5f).clip);
            Assert.IsNull(HitSoundPlan.Select(false, default, null, 0.5f).clip);
        }
    }
}

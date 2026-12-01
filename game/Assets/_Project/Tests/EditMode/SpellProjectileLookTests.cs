using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using HexFall.Player.Actions;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // Per-spell projectile visuals: the optional prefab on a spell, and a bolt that keeps its own look.
    public class SpellProjectileLookTests
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            BoltPool.Clear();
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private T Track<T>(T o) where T : Object
        {
            _made.Add(o);
            return o;
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(target, value);

        private static readonly Color SpellColor = new Color(1f, 0.2f, 0f);

        private SpellDefinition NewSpell(float sizeScale = 1f)
        {
            var spell = Track(ScriptableObject.CreateInstance<SpellDefinition>());
            Set(spell, "color", SpellColor);
            Set(spell, "pattern", CastPattern.Single);
            Set(spell, "projectile", new SpellDefinition.ProjectileSettings
            {
                speed = 10f, weight = 0f, drag = 0f, curveDegreesPerSecond = 0f, sizeScale = sizeScale, lifetimeSeconds = 3f,
            });
            return spell;
        }

        private static Gradient RedGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.red, 0f), new GradientColorKey(Color.red, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        private Bolt NewBolt(bool tint)
        {
            var go = Track(new GameObject("Bolt"));
            go.AddComponent<MeshRenderer>();
            var trail = go.AddComponent<TrailRenderer>();
            trail.colorGradient = RedGradient();
            Set(go.AddComponent<Bolt>(), "tintWithSpell", tint);
            return go.GetComponent<Bolt>();
        }

        // ---- the spell's prefab ----

        [Test]
        public void AProjectilePrefabOnTheSpellWinsOverTheCastersDefault()
        {
            var spell = NewSpell();
            var own = Track(new GameObject("Own")).AddComponent<Bolt>();
            var fallback = Track(new GameObject("Default")).AddComponent<Bolt>();
            Set(spell, "projectilePrefab", own);
            Assert.AreSame(own, spell.ProjectilePrefab);
            Assert.AreSame(own, spell.ProjectileOr(fallback));
        }

        [Test]
        public void ASpellWithoutAProjectilePrefabUsesTheCastersDefault()
        {
            var spell = NewSpell();
            var fallback = Track(new GameObject("Default")).AddComponent<Bolt>();
            Assert.IsNull(spell.ProjectilePrefab);
            Assert.AreSame(fallback, spell.ProjectileOr(fallback));
        }

        // ---- the bolt look ----

        [Test]
        public void ABoltThatDoesNotTintKeepsItsRendererAndTrailLook()
        {
            var bolt = NewBolt(false);
            var gradient = bolt.GetComponent<TrailRenderer>().colorGradient;
            bolt.Launch(null, Vector3.forward, NewSpell().Projectile, 18, NewSpell());

            Assert.IsFalse(bolt.GetComponent<MeshRenderer>().HasPropertyBlock(), "no property block on the renderer");
            foreach (var key in bolt.GetComponent<TrailRenderer>().colorGradient.colorKeys)
                Assert.AreEqual(Color.red, key.color, "the trail keeps its own colour");
            Assert.AreEqual(gradient.colorKeys.Length, bolt.GetComponent<TrailRenderer>().colorGradient.colorKeys.Length);
        }

        [Test]
        public void ABoltThatDoesNotTintStillFollowsTheSpellSize()
        {
            var bolt = NewBolt(false);
            var spell = NewSpell(2f);
            bolt.Launch(null, Vector3.forward, spell.Projectile, 18, spell);
            Assert.AreEqual(2f, bolt.transform.localScale.x, 1e-4f);
            Assert.AreEqual(2f, bolt.GetComponent<TrailRenderer>().widthMultiplier, 1e-4f);
        }

        [Test]
        public void ABoltThatTintsStillTakesTheSpellColour()
        {
            var bolt = NewBolt(true);
            var spell = NewSpell();
            bolt.Launch(null, Vector3.forward, spell.Projectile, 18, spell);

            var block = new MaterialPropertyBlock();
            bolt.GetComponent<MeshRenderer>().GetPropertyBlock(block);
            Assert.AreEqual(SpellColor.r, block.GetColor(BaseColorId).r, 1e-4f);
            Assert.AreEqual(SpellColor.g, block.GetColor(BaseColorId).g, 1e-4f);
            Assert.AreEqual(SpellColor.r, bolt.GetComponent<TrailRenderer>().colorGradient.colorKeys[0].color.r, 1e-4f);
            Assert.AreEqual(SpellColor.g, bolt.GetComponent<TrailRenderer>().colorGradient.colorKeys[0].color.g, 1e-4f);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ALaunchRestartsTheChildParticlesSoAReusedBoltCarriesNone(bool tint)
        {
            var bolt = NewBolt(tint);
            var child = Track(new GameObject("Sparks"));
            child.transform.SetParent(bolt.transform, false);
            var ps = child.AddComponent<ParticleSystem>();
            ps.Emit(5);
            Assert.AreEqual(5, ps.particleCount, "setup: particles from the last flight");

            var spell = NewSpell();
            bolt.Launch(null, Vector3.forward, spell.Projectile, 18, spell);

            Assert.AreEqual(0, ps.particleCount, "the last flight's particles are gone");
            Assert.IsTrue(ps.isPlaying, "and the system plays again");
        }

        // ---- the caster ----

        private PlayerCombat NewCombat(Bolt fallback)
        {
            var go = Track(new GameObject("Wizard"));
            var combat = go.AddComponent<PlayerCombat>();
            typeof(PlayerCombat).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(combat, null);
            Set(combat, "boltPrefab", fallback);
            combat.AimOverride = () => new Vector3(0f, 1.3f, 50f);
            return combat;
        }

        private Bolt InactivePrefab(string name)
        {
            var go = Track(new GameObject(name));
            go.SetActive(false);
            return go.AddComponent<Bolt>();
        }

        // The prefab the one live pooled bolt came from.
        private static Bolt FiredFrom(params Bolt[] prefabs)
        {
            foreach (var bolt in Object.FindObjectsByType<Bolt>(FindObjectsInactive.Include))
                if (System.Array.IndexOf(prefabs, bolt) < 0 && bolt.gameObject.activeInHierarchy) return bolt.PoolKey;
            return null;
        }

        private void Fire(PlayerCombat combat)
        {
            var t = Time.time;
            combat.Machine.Tick(new ActionIntent(true, false), t);
            combat.Machine.Tick(new ActionIntent(false, false), t + 0.5f);
        }

        private void TrackPooled(params Bolt[] prefabs)
        {
            foreach (var bolt in Object.FindObjectsByType<Bolt>(FindObjectsInactive.Include))
                if (System.Array.IndexOf(prefabs, bolt) < 0) _made.Add(bolt.gameObject);
        }

        // Registers the pooled bolt for cleanup before asserting, so a failed assert cannot leak an active bolt.
        private Bolt FireAndTrack(PlayerCombat combat, params Bolt[] prefabs)
        {
            Fire(combat);
            var firedFrom = FiredFrom(prefabs);
            TrackPooled(prefabs);
            return firedFrom;
        }

        [Test]
        public void ASpellWithItsOwnProjectileFiresThatPrefab()
        {
            var fallback = InactivePrefab("Default");
            var own = InactivePrefab("Own");
            var combat = NewCombat(fallback);
            var spell = NewSpell();
            Set(spell, "projectilePrefab", own);
            combat.SetSpell(spell);

            var firedFrom = FireAndTrack(combat, fallback, own);

            Assert.AreSame(own, firedFrom);
        }

        [Test]
        public void ASpellWithoutItsOwnProjectileFiresTheDefaultPrefab()
        {
            var fallback = InactivePrefab("Default");
            var combat = NewCombat(fallback);
            combat.SetSpell(NewSpell());

            var firedFrom = FireAndTrack(combat, fallback);

            Assert.AreSame(fallback, firedFrom);
        }

        [Test]
        public void ASpellWithItsOwnProjectileFiresItEvenWhenTheCasterHasNoDefault()
        {
            var own = InactivePrefab("Own");
            var combat = NewCombat(null);
            var spell = NewSpell();
            Set(spell, "projectilePrefab", own);
            combat.SetSpell(spell);

            var firedFrom = FireAndTrack(combat, own);

            Assert.AreSame(own, firedFrom);
        }

        [Test]
        public void WithNoActiveSpellTheDefaultPrefabIsFired()
        {
            var fallback = InactivePrefab("Default");
            var combat = NewCombat(fallback);
            combat.SetSpell(null);

            var firedFrom = FireAndTrack(combat, fallback);

            Assert.IsNull(combat.ActiveSpell);
            Assert.AreSame(fallback, firedFrom);
        }
    }
}

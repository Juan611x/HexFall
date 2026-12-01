using System.Linq;
using System.Reflection;
using HexFall.Player;
using HexFall.Player.Spells;
using HexFall.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // The fire spell's pickup visual: the fire orb sphere, orbiting flame cards, rising embers and smoke, a flickering
    // red-orange light (pure LightFlicker function driven by FireOrbLight) and the looping flame sound, assigned to
    // Spell_Fire so SpellPickup shows it.
    public class FireOrbPickupVisualTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Pickups/PickupVisual_Fire.prefab";
        private const string SpellPath = "Assets/_Project/Spells/Spell_Fire.asset";
        private const string OrbMaterialPath = "Assets/_Project/VFX/FireOrb/Materials/M_FireOrb.mat";
        private const string CardMaterialPath = "Assets/_Project/VFX/FireOrb/Materials/M_FlameCard.mat";
        private const string ClipName = "FireballFlames";

        private readonly System.Collections.Generic.List<Object> _made = new System.Collections.Generic.List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private static GameObject LoadPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, PrefabPath);
            return prefab;
        }

        private static ParticleSystem Particles(GameObject prefab, string name)
        {
            var ps = prefab.GetComponentsInChildren<ParticleSystem>(true).FirstOrDefault(p => p.name == name);
            Assert.IsNotNull(ps, name);
            return ps;
        }

        // ---- LightFlicker (pure) ---------------------------------------------------------------------------------

        [Test]
        public void Flicker_stays_inside_the_depth_band_for_any_time_and_seed()
        {
            for (float seed = 0f; seed < 50f; seed += 7.3f)
                for (float t = -5f; t < 200f; t += 0.037f)
                {
                    float f = LightFlicker.Factor(t, seed, 0.25f);
                    Assert.That(f, Is.InRange(0.75f - 1e-5f, 1.25f + 1e-5f), "t " + t + " seed " + seed);
                }
        }

        [Test]
        public void Flicker_is_deterministic_per_time_and_seed()
        {
            Assert.AreEqual(LightFlicker.Factor(3.21f, 4f, 0.3f), LightFlicker.Factor(3.21f, 4f, 0.3f));
            Assert.AreNotEqual(LightFlicker.Factor(3.21f, 4f, 0.3f), LightFlicker.Factor(3.21f, 9f, 0.3f), "another seed flickers differently");
        }

        [Test]
        public void Flicker_actually_moves_and_never_jumps()
        {
            float min = float.MaxValue, max = float.MinValue, biggestStep = 0f, last = LightFlicker.Factor(0f, 2f, 0.3f);
            for (float t = 0.01f; t < 30f; t += 0.01f)
            {
                float f = LightFlicker.Factor(t, 2f, 0.3f);
                min = Mathf.Min(min, f);
                max = Mathf.Max(max, f);
                biggestStep = Mathf.Max(biggestStep, Mathf.Abs(f - last));
                last = f;
            }

            Assert.Greater(max - min, 0.3f, "uses most of the band");
            Assert.Less(biggestStep, 0.1f, "smooth at 100 Hz");
        }

        [Test]
        public void Flicker_with_no_depth_or_a_bad_time_is_neutral()
        {
            Assert.AreEqual(1f, LightFlicker.Factor(5f, 1f, 0f), 1e-6f);
            Assert.AreEqual(1f, LightFlicker.Factor(5f, 1f, -1f), 1e-6f);
            Assert.AreEqual(1f, LightFlicker.Factor(float.NaN, 1f, 0.3f));
            Assert.AreEqual(1f, LightFlicker.Factor(float.PositiveInfinity, 1f, 0.3f));
            Assert.AreEqual(1f, LightFlicker.Factor(1f, float.NaN, 0.3f));
        }

        [Test]
        public void FireOrbLight_scales_the_base_intensity_by_the_flicker()
        {
            var go = new GameObject("light");
            _made.Add(go);
            var light = go.AddComponent<Light>();
            var driver = go.AddComponent<FireOrbLight>();
            driver.Configure(light, baseIntensity: 2f, depth: 0.25f, speed: 1f, seed: 3f);

            driver.Apply(1.7f);

            Assert.AreEqual(2f * LightFlicker.Factor(1.7f, 3f, 0.25f), light.intensity, 1e-5f);
        }

        // ---- looping sound ---------------------------------------------------------------------------------------

        [Test]
        public void FireOrbAudio_sets_the_volume_from_the_effects_level()
        {
            var go = new GameObject("audio");
            _made.Add(go);
            var source = go.AddComponent<AudioSource>();
            var audio = go.AddComponent<FireOrbAudio>();
            audio.Configure(source, baseVolume: 0.6f);

            audio.ApplyVolume(0.5f);
            Assert.AreEqual(SpatialSfx.Scaled(0.6f, 0.5f), source.volume, 1e-6f);

            audio.ApplyVolume(0f);
            Assert.AreEqual(0f, source.volume, 1e-6f, "muted effects mute the fire");
        }

        // ---- prefab ----------------------------------------------------------------------------------------------

        [Test]
        public void Prefab_has_the_fire_orb_sphere_without_shadows()
        {
            var renderer = LoadPrefab().GetComponentsInChildren<MeshRenderer>(true)
                .FirstOrDefault(r => r.sharedMaterial == AssetDatabase.LoadAssetAtPath<Material>(OrbMaterialPath));
            Assert.IsNotNull(renderer, "a MeshRenderer with M_FireOrb");
            Assert.AreEqual("AirShield", renderer.GetComponent<MeshFilter>().sharedMesh.name);
            Assert.AreEqual(ShadowCastingMode.Off, renderer.shadowCastingMode);
            Assert.IsFalse(renderer.receiveShadows);
        }

        [Test]
        public void Prefab_has_five_flame_cards_sharing_the_card_material()
        {
            var cards = LoadPrefab().GetComponentInChildren<FlameCards>(true);
            Assert.IsNotNull(cards);
            var renderers = (Renderer[])typeof(FlameCards).GetField("cards", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(cards);
            Assert.AreEqual(5, renderers.Length);
            var material = AssetDatabase.LoadAssetAtPath<Material>(CardMaterialPath);
            foreach (var r in renderers)
            {
                Assert.AreEqual(material, r.sharedMaterial);
                Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode);
                Assert.IsFalse(r.enabled, "hidden until the scheduler fades them in");
                Assert.IsTrue(r.transform.IsChildOf(cards.transform));
            }
        }

        [Test]
        public void Prefab_has_rising_additive_embers_few_per_second()
        {
            var embers = Particles(LoadPrefab(), "Embers");
            var main = embers.main;
            Assert.AreEqual(ParticleSystemSimulationSpace.Local, main.simulationSpace);
            Assert.IsTrue(main.loop);
            Assert.LessOrEqual(main.maxParticles, 40);
            Assert.That(embers.emission.rateOverTime.constant, Is.InRange(2f, 12f), "a few per second");
            Assert.Greater(embers.velocityOverLifetime.y.constantMax + main.startSpeed.constantMax, 0.2f, "rises");
            Assert.IsTrue(embers.colorOverLifetime.enabled, "fades");
            var material = embers.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            Assert.AreEqual(1f, material.GetFloat("_DstBlend"), "additive");
            Assert.AreEqual(ShadowCastingMode.Off, embers.GetComponent<ParticleSystemRenderer>().shadowCastingMode);
        }

        [Test]
        public void Particle_velocity_curves_share_one_mode()
        {
            foreach (var name in new[] { "Embers", "Smoke" })
            {
                var v = Particles(LoadPrefab(), name).velocityOverLifetime;
                Assert.IsTrue(v.enabled, name);
                Assert.AreEqual(v.x.mode, v.y.mode, name + " x/y");
                Assert.AreEqual(v.y.mode, v.z.mode, name + " y/z");
            }
        }

        [Test]
        public void Prefab_has_soft_dark_alpha_blended_smoke_in_low_count()
        {
            var smoke = Particles(LoadPrefab(), "Smoke");
            var main = smoke.main;
            Assert.LessOrEqual(main.maxParticles, 20);
            Assert.That(smoke.emission.rateOverTime.constant, Is.InRange(1f, 6f));
            var color = main.startColor.color;
            Assert.Less(color.r + color.g + color.b, 1.2f, "dark");
            Assert.Less(color.a, 0.6f, "soft");
            Assert.Greater(smoke.shape.position.y, 0.2f, "starts above the orb");
            var material = smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            Assert.AreEqual((float)BlendMode.OneMinusSrcAlpha, material.GetFloat("_DstBlend"), "alpha blend");
            Assert.IsTrue(smoke.sizeOverLifetime.enabled, "it grows");
        }

        [Test]
        public void Prefab_has_a_short_red_orange_point_light_without_shadows_driven_by_the_flicker()
        {
            var light = LoadPrefab().GetComponentInChildren<Light>(true);
            Assert.IsNotNull(light);
            Assert.AreEqual(LightType.Point, light.type);
            Assert.AreEqual(LightShadows.None, light.shadows);
            Assert.That(light.range, Is.InRange(1f, 5f), "short range");
            Assert.Greater(light.color.r, light.color.g);
            Assert.Greater(light.color.g, light.color.b);
            Assert.Greater(light.color.r, 0.9f);
            var driver = light.GetComponent<FireOrbLight>();
            Assert.IsNotNull(driver);
            Assert.AreSame(light, typeof(FireOrbLight).GetField("target", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(driver));
        }

        [Test]
        public void Prefab_loops_the_flame_sound_in_3d_with_a_short_linear_rolloff()
        {
            var source = LoadPrefab().GetComponentInChildren<AudioSource>(true);
            Assert.IsNotNull(source);
            Assert.AreEqual(ClipName, source.clip != null ? source.clip.name : null);
            Assert.IsTrue(source.loop);
            Assert.IsFalse(source.playOnAwake, "FireOrbAudio starts it with the effects volume");
            Assert.AreEqual(1f, source.spatialBlend);
            Assert.AreEqual(AudioRolloffMode.Linear, source.rolloffMode);
            Assert.LessOrEqual(source.maxDistance, 15f);
            Assert.Less(source.minDistance, source.maxDistance);
            var driver = source.GetComponent<FireOrbAudio>();
            Assert.IsNotNull(driver);
            Assert.AreSame(source, typeof(FireOrbAudio).GetField("source", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(driver));
        }

        // ---- spell ----------------------------------------------------------------------------------------------

        [Test]
        public void Spell_fire_shows_this_prefab_as_its_pickup_visual()
        {
            var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>(SpellPath);
            Assert.IsNotNull(spell, SpellPath);
            Assert.AreEqual(LoadPrefab(), spell.PickupVisual);
        }

        [Test]
        public void A_spell_pickup_holding_fire_shows_the_orb_and_hides_the_tinted_sphere()
        {
            var pickupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/Pickup_Spell.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pickupPrefab);
            _made.Add(go);
            var pickup = go.GetComponent<SpellPickup>();
            typeof(SpellPickup).GetField("spell", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(pickup, AssetDatabase.LoadAssetAtPath<SpellDefinition>(SpellPath));

            pickup.Hold(AssetDatabase.LoadAssetAtPath<SpellDefinition>(SpellPath));

            Assert.IsNotNull(pickup.ShownVisual);
            Assert.IsNotNull(pickup.ShownVisual.GetComponentInChildren<FlameCards>(true));
            var tint = (Renderer)typeof(SpellPickup).GetField("tint", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(pickup);
            Assert.IsFalse(tint.enabled);
        }
    }
}

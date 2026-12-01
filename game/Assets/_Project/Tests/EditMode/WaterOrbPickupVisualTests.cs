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
    // The water spell's pickup visual: the water orb sphere, curved flowing water bands (the fire orb's FlameBands
    // adapter with the water shader), droplets that drip and fall, a few tiny rising bubbles, a cyan-blue light with a
    // slow gentle pulse (pure LightPulse function driven by FireOrbLight in Pulse mode) and the looping water jet sound,
    // assigned to Spell_Water so SpellPickup shows it.
    public class WaterOrbPickupVisualTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Pickups/PickupVisual_Water.prefab";
        private const string SpellPath = "Assets/_Project/Spells/Spell_Water.asset";
        private const string OrbMaterialPath = "Assets/_Project/VFX/WaterOrb/Materials/M_WaterOrb.mat";
        private const string BandMaterialPath = "Assets/_Project/VFX/WaterOrb/Materials/M_WaterBand.mat";
        private const string ClipName = "WaterJet";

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

        // ---- LightPulse (pure) -----------------------------------------------------------------------------------

        [Test]
        public void Pulse_stays_inside_the_depth_band_for_any_time_and_seed()
        {
            for (float seed = 0f; seed < 50f; seed += 7.3f)
                for (float t = -5f; t < 300f; t += 0.11f)
                {
                    float f = LightPulse.Factor(t, seed, 0.25f);
                    Assert.That(f, Is.InRange(0.75f - 1e-5f, 1.25f + 1e-5f), "t " + t + " seed " + seed);
                }
        }

        [Test]
        public void Pulse_is_deterministic_per_time_and_seed()
        {
            Assert.AreEqual(LightPulse.Factor(3.21f, 4f, 0.3f), LightPulse.Factor(3.21f, 4f, 0.3f));
            Assert.AreNotEqual(LightPulse.Factor(3.21f, 4f, 0.3f), LightPulse.Factor(3.21f, 9f, 0.3f), "another seed pulses differently");
        }

        [Test]
        public void Pulse_is_slow_and_gentle_and_uses_the_band()
        {
            float min = float.MaxValue, max = float.MinValue, biggestStep = 0f, last = LightPulse.Factor(0f, 2f, 0.3f);
            int turns = 0;
            float lastSlope = 0f;
            for (float t = 0.01f; t < 60f; t += 0.01f)
            {
                float f = LightPulse.Factor(t, 2f, 0.3f);
                min = Mathf.Min(min, f);
                max = Mathf.Max(max, f);
                biggestStep = Mathf.Max(biggestStep, Mathf.Abs(f - last));
                float slope = f - last;
                if (lastSlope != 0f && Mathf.Sign(slope) != Mathf.Sign(lastSlope)) turns++;
                if (slope != 0f) lastSlope = slope;
                last = f;
            }

            Assert.Greater(max - min, 0.3f, "uses most of the band");
            Assert.Less(biggestStep, 0.012f, "very smooth at 100 Hz");
            Assert.Less(turns, 60, "fewer than one turn per second over a minute: nothing like the quick fire flicker");
        }

        [Test]
        public void Pulse_with_no_depth_or_a_bad_input_is_neutral()
        {
            Assert.AreEqual(1f, LightPulse.Factor(5f, 1f, 0f), 1e-6f);
            Assert.AreEqual(1f, LightPulse.Factor(5f, 1f, -1f), 1e-6f);
            Assert.AreEqual(1f, LightPulse.Factor(float.NaN, 1f, 0.3f));
            Assert.AreEqual(1f, LightPulse.Factor(float.PositiveInfinity, 1f, 0.3f));
            Assert.AreEqual(1f, LightPulse.Factor(1f, float.NaN, 0.3f));
        }

        [Test]
        public void The_light_driver_pulses_in_pulse_mode_and_still_flickers_by_default()
        {
            var go = new GameObject("light");
            _made.Add(go);
            var light = go.AddComponent<Light>();
            var driver = go.AddComponent<FireOrbLight>();

            driver.Configure(light, baseIntensity: 2f, depth: 0.25f, speed: 1f, seed: 3f, FireOrbLight.Motion.Pulse);
            driver.Apply(1.7f);
            Assert.AreEqual(2f * LightPulse.Factor(1.7f, 3f, 0.25f), light.intensity, 1e-5f);

            driver.Configure(light, baseIntensity: 2f, depth: 0.25f, speed: 1f, seed: 3f);
            driver.Apply(1.7f);
            Assert.AreEqual(2f * LightFlicker.Factor(1.7f, 3f, 0.25f), light.intensity, 1e-5f, "the default motion is the fire flicker");
        }

        // ---- prefab ----------------------------------------------------------------------------------------------

        [Test]
        public void Prefab_has_the_water_orb_sphere_without_shadows()
        {
            var renderer = LoadPrefab().GetComponentsInChildren<MeshRenderer>(true)
                .FirstOrDefault(r => r.sharedMaterial == AssetDatabase.LoadAssetAtPath<Material>(OrbMaterialPath));
            Assert.IsNotNull(renderer, "a MeshRenderer with M_WaterOrb");
            Assert.AreEqual("AirShield", renderer.GetComponent<MeshFilter>().sharedMesh.name);
            Assert.AreEqual(ShadowCastingMode.Off, renderer.shadowCastingMode);
            Assert.IsFalse(renderer.receiveShadows);
        }

        [Test]
        public void Prefab_has_five_water_bands_sharing_the_band_material_that_hug_the_middle_of_the_orb()
        {
            var bands = LoadPrefab().GetComponentInChildren<FlameBands>(true);
            Assert.IsNotNull(bands);
            var renderers = (Renderer[])typeof(FlameBands).GetField("bands", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(bands);
            Assert.AreEqual(5, renderers.Length);
            var material = AssetDatabase.LoadAssetAtPath<Material>(BandMaterialPath);
            foreach (var r in renderers)
            {
                Assert.AreEqual(material, r.sharedMaterial);
                Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode);
                Assert.IsFalse(r.enabled, "hidden until the scheduler fades them in");
                Assert.IsTrue(r.transform.IsChildOf(bands.transform));
            }

            float Field(string name) => (float)typeof(FlameBands).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(bands);
            Assert.That(Field("arcDegrees"), Is.InRange(40f, 90f), "wide streams");
            Assert.That(Field("minHeight"), Is.InRange(0.1f, 0.35f));
            Assert.That(Field("maxHeight"), Is.InRange(0.65f, 0.9f), "does not reach the poles");
            Assert.Less(Field("angularSpeedDegrees"), 70f, "water drifts slower than fire licks");
        }

        [Test]
        public void Prefab_has_droplets_that_drip_from_the_bottom_and_fall_with_gravity()
        {
            var drops = Particles(LoadPrefab(), "Droplets");
            var main = drops.main;
            Assert.Greater(main.gravityModifier.constant, 0.2f, "they fall");
            Assert.IsTrue(main.loop);
            Assert.LessOrEqual(main.maxParticles, 24);
            Assert.That(drops.emission.rateOverTime.constant, Is.InRange(1f, 8f), "a few per second");
            Assert.LessOrEqual(main.startSize.constantMax, 0.1f, "small");
            Assert.Less(drops.shape.position.y, -0.2f, "emitted from the bottom of the orb");
            Assert.IsTrue(drops.colorOverLifetime.enabled, "fades");
            var renderer = drops.GetComponent<ParticleSystemRenderer>();
            Assert.AreEqual((float)BlendMode.OneMinusSrcAlpha, renderer.sharedMaterial.GetFloat("_DstBlend"), "alpha blend");
            Assert.AreEqual(ShadowCastingMode.Off, renderer.shadowCastingMode);
        }

        [Test]
        public void Prefab_has_a_few_tiny_bubbles_that_rise_and_fade()
        {
            var bubbles = Particles(LoadPrefab(), "Bubbles");
            var main = bubbles.main;
            Assert.AreEqual(ParticleSystemSimulationSpace.Local, main.simulationSpace);
            Assert.IsTrue(main.loop);
            Assert.LessOrEqual(main.maxParticles, 20);
            Assert.That(bubbles.emission.rateOverTime.constant, Is.InRange(1f, 6f), "a few per second");
            Assert.LessOrEqual(main.startSize.constantMax, 0.08f, "tiny");
            Assert.IsTrue(bubbles.velocityOverLifetime.enabled);
            Assert.Greater(bubbles.velocityOverLifetime.y.constantMax + main.startSpeed.constantMax, 0.1f, "rises");
            Assert.IsTrue(bubbles.colorOverLifetime.enabled, "fades");
            Assert.AreEqual(ShadowCastingMode.Off, bubbles.GetComponent<ParticleSystemRenderer>().shadowCastingMode);
        }

        [Test]
        public void Particle_velocity_curves_share_one_mode()
        {
            foreach (var name in new[] { "Droplets", "Bubbles" })
            {
                var v = Particles(LoadPrefab(), name).velocityOverLifetime;
                if (!v.enabled) continue;
                Assert.AreEqual(v.x.mode, v.y.mode, name + " x/y");
                Assert.AreEqual(v.y.mode, v.z.mode, name + " y/z");
            }
            var bubbles = Particles(LoadPrefab(), "Bubbles").velocityOverLifetime;
            Assert.IsTrue(bubbles.enabled, "the bubbles rise through the velocity module");
        }

        [Test]
        public void Prefab_has_a_short_cyan_blue_point_light_without_shadows_driven_by_the_pulse()
        {
            var light = LoadPrefab().GetComponentInChildren<Light>(true);
            Assert.IsNotNull(light);
            Assert.AreEqual(LightType.Point, light.type);
            Assert.AreEqual(LightShadows.None, light.shadows);
            Assert.That(light.range, Is.InRange(1f, 5f), "short range");
            Assert.Greater(light.color.b, light.color.g, "blue");
            Assert.Greater(light.color.g, light.color.r, "cyan-ish: more green than red");
            Assert.Greater(light.color.b, 0.9f);
            var driver = light.GetComponent<FireOrbLight>();
            Assert.IsNotNull(driver);
            Assert.AreSame(light, typeof(FireOrbLight).GetField("target", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(driver));
            Assert.AreEqual(FireOrbLight.Motion.Pulse, typeof(FireOrbLight).GetField("motion", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(driver));
        }

        [Test]
        public void Prefab_loops_the_water_jet_quietly_in_3d_with_a_short_linear_rolloff()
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
            float baseVolume = (float)typeof(FireOrbAudio).GetField("baseVolume", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(driver);
            Assert.That(baseVolume, Is.InRange(0.05f, 0.35f), "quiet");
        }

        // ---- spell ----------------------------------------------------------------------------------------------

        [Test]
        public void Spell_water_shows_this_prefab_as_its_pickup_visual()
        {
            var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>(SpellPath);
            Assert.IsNotNull(spell, SpellPath);
            Assert.AreEqual(LoadPrefab(), spell.PickupVisual);
        }

        [Test]
        public void A_spell_pickup_holding_water_shows_the_orb_and_hides_the_tinted_sphere()
        {
            var pickupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/Pickup_Spell.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pickupPrefab);
            _made.Add(go);
            var pickup = go.GetComponent<SpellPickup>();
            var water = AssetDatabase.LoadAssetAtPath<SpellDefinition>(SpellPath);
            typeof(SpellPickup).GetField("spell", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(pickup, water);

            pickup.Hold(water);

            Assert.IsNotNull(pickup.ShownVisual);
            Assert.IsNotNull(pickup.ShownVisual.GetComponentInChildren<FlameBands>(true));
            Assert.IsNotNull(pickup.ShownVisual.GetComponentsInChildren<ParticleSystem>(true).FirstOrDefault(p => p.name == "Droplets"));
            var tint = (Renderer)typeof(SpellPickup).GetField("tint", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(pickup);
            Assert.IsFalse(tint.enabled);
        }
    }
}

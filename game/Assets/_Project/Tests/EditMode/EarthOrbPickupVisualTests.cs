using System.Linq;
using System.Reflection;
using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // The earth spell's pickup visual: the opaque earth orb sphere, six orbiting rock chunks (RockChunks adapter), slow
    // dust motes and a few falling pebbles, a short amber light with a slow subtle pulse (LightPulse driven by
    // FireOrbLight in Pulse mode) and a quiet looping gravel grind derived from the repo's CC0 rock impacts, assigned to
    // Spell_Earth so SpellPickup shows it.
    public class EarthOrbPickupVisualTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Pickups/PickupVisual_Earth.prefab";
        private const string SpellPath = "Assets/_Project/Spells/Spell_Earth.asset";
        private const string OrbMaterialPath = "Assets/_Project/VFX/EarthOrb/Materials/M_EarthOrb.mat";
        private const string ChunkMaterialPath = "Assets/_Project/VFX/EarthOrb/Materials/M_EarthChunk.mat";
        private const string ClipPath = "Assets/ThirdParty/OpenGameArt/RubberduckBreakingFallingHit/EarthGrind.wav";
        private const string WaterPrefabPath = "Assets/_Project/Prefabs/Pickups/PickupVisual_Water.prefab";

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

        private static FieldInfo PrivateField(System.Type type, string name) => type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);

        [Test]
        public void Prefab_has_the_earth_orb_sphere_without_shadows()
        {
            var renderer = LoadPrefab().GetComponentsInChildren<MeshRenderer>(true)
                .FirstOrDefault(r => r.sharedMaterial == AssetDatabase.LoadAssetAtPath<Material>(OrbMaterialPath));
            Assert.IsNotNull(renderer, "a MeshRenderer with M_EarthOrb");
            Assert.AreEqual("AirShield", renderer.GetComponent<MeshFilter>().sharedMesh.name);
            Assert.AreEqual(ShadowCastingMode.Off, renderer.shadowCastingMode);
            Assert.IsFalse(renderer.receiveShadows);
        }

        [Test]
        public void Prefab_has_six_rock_chunks_sharing_the_chunk_material()
        {
            var adapter = LoadPrefab().GetComponentInChildren<RockChunks>(true);
            Assert.IsNotNull(adapter);
            var renderers = (Renderer[])PrivateField(typeof(RockChunks), "chunks").GetValue(adapter);
            Assert.That(renderers.Length, Is.InRange(5, 7));
            var material = AssetDatabase.LoadAssetAtPath<Material>(ChunkMaterialPath);
            foreach (var r in renderers)
            {
                Assert.AreEqual(material, r.sharedMaterial);
                Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode);
                Assert.IsFalse(r.enabled, "hidden until the orbit fades them in");
                Assert.IsTrue(r.transform.IsChildOf(adapter.transform));
                Assert.IsNotNull(r.GetComponent<MeshFilter>());
            }
            Assert.AreEqual(0.5f, adapter.OrbRadius, 1e-4f, "wraps the unit AirShield sphere");
        }

        [Test]
        public void Prefab_has_slow_dust_motes_drifting_down()
        {
            var dust = Particles(LoadPrefab(), "Dust");
            var main = dust.main;
            Assert.IsTrue(main.loop);
            Assert.AreEqual(ParticleSystemSimulationSpace.Local, main.simulationSpace);
            Assert.LessOrEqual(main.maxParticles, 40);
            Assert.That(dust.emission.rateOverTime.constant, Is.InRange(2f, 12f));
            Assert.LessOrEqual(main.startSize.constantMax, 0.07f, "tiny motes");
            Assert.IsTrue(dust.velocityOverLifetime.enabled);
            Assert.Less(dust.velocityOverLifetime.y.constantMax, -0.02f, "drifts down");
            Assert.Greater(dust.velocityOverLifetime.y.constantMin, -0.3f, "slowly");
            Assert.IsTrue(dust.colorOverLifetime.enabled, "fades");
            var renderer = dust.GetComponent<ParticleSystemRenderer>();
            Assert.AreEqual((float)BlendMode.OneMinusSrcAlpha, renderer.sharedMaterial.GetFloat("_DstBlend"), "alpha blend");
            Assert.AreEqual(ShadowCastingMode.Off, renderer.shadowCastingMode);
        }

        [Test]
        public void Prefab_has_a_few_small_pebbles_that_fall_with_gravity()
        {
            var pebbles = Particles(LoadPrefab(), "Pebbles");
            var main = pebbles.main;
            Assert.AreEqual(ParticleSystemSimulationSpace.World, main.simulationSpace, "they fall through the world, not with the bobbing orb");
            Assert.Greater(main.gravityModifier.constant, 0.5f, "they fall");
            Assert.IsTrue(main.loop);
            Assert.LessOrEqual(main.maxParticles, 12);
            Assert.That(pebbles.emission.rateOverTime.constant, Is.InRange(0.3f, 3f), "a few");
            Assert.LessOrEqual(main.startSize.constantMax, 0.05f, "small");
            Assert.Less(pebbles.shape.position.y, -0.1f, "shed from the lower half of the orb");
            Assert.AreEqual(ShadowCastingMode.Off, pebbles.GetComponent<ParticleSystemRenderer>().shadowCastingMode);
        }

        [Test]
        public void Particle_velocity_curves_share_one_mode()
        {
            foreach (var name in new[] { "Dust", "Pebbles" })
            {
                var v = Particles(LoadPrefab(), name).velocityOverLifetime;
                if (!v.enabled) continue;
                Assert.AreEqual(v.x.mode, v.y.mode, name + " x/y");
                Assert.AreEqual(v.y.mode, v.z.mode, name + " y/z");
            }
            Assert.IsTrue(Particles(LoadPrefab(), "Dust").velocityOverLifetime.enabled, "the dust drifts through the velocity module");
        }

        [Test]
        public void Prefab_has_a_short_amber_point_light_without_shadows_driven_by_a_slow_subtle_pulse()
        {
            var light = LoadPrefab().GetComponentInChildren<Light>(true);
            Assert.IsNotNull(light);
            Assert.AreEqual(LightType.Point, light.type);
            Assert.AreEqual(LightShadows.None, light.shadows);
            Assert.That(light.range, Is.InRange(1f, 4f), "short range");
            Assert.Greater(light.color.r, light.color.g, "amber: red above green");
            Assert.Greater(light.color.g, light.color.b, "amber: green above blue");
            Assert.Greater(light.color.r, 0.9f);
            var driver = light.GetComponent<FireOrbLight>();
            Assert.IsNotNull(driver);
            Assert.AreSame(light, PrivateField(typeof(FireOrbLight), "target").GetValue(driver));
            Assert.AreEqual(FireOrbLight.Motion.Pulse, PrivateField(typeof(FireOrbLight), "motion").GetValue(driver));
            Assert.LessOrEqual((float)PrivateField(typeof(FireOrbLight), "depth").GetValue(driver), 0.2f, "subtle");
            Assert.LessOrEqual((float)PrivateField(typeof(FireOrbLight), "speed").GetValue(driver), 1f, "slow");
        }

        [Test]
        public void Prefab_loops_the_gravel_grind_quietly_in_3d_with_a_short_linear_rolloff()
        {
            var source = LoadPrefab().GetComponentInChildren<AudioSource>(true);
            Assert.IsNotNull(source);
            Assert.AreEqual("EarthGrind", source.clip != null ? source.clip.name : null);
            Assert.IsTrue(source.loop);
            Assert.IsFalse(source.playOnAwake, "FireOrbAudio starts it with the effects volume");
            Assert.AreEqual(1f, source.spatialBlend);
            Assert.AreEqual(AudioRolloffMode.Linear, source.rolloffMode);
            Assert.LessOrEqual(source.maxDistance, 15f);
            Assert.Less(source.minDistance, source.maxDistance);
            var driver = source.GetComponent<FireOrbAudio>();
            Assert.IsNotNull(driver);
            Assert.AreSame(source, PrivateField(typeof(FireOrbAudio), "source").GetValue(driver));
            float baseVolume = (float)PrivateField(typeof(FireOrbAudio), "baseVolume").GetValue(driver);
            Assert.That(baseVolume, Is.InRange(0.05f, 0.35f), "quiet");
        }

        [Test]
        public void The_grind_clip_is_a_mono_loop_that_closes_without_a_click()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
            Assert.IsNotNull(clip, ClipPath);
            Assert.AreEqual(1, clip.channels);
            Assert.GreaterOrEqual(clip.length, 4f, "long enough not to read as a repeating blip");
            // The imported clip is Vorbis-compressed (GetData is not available), so read the 16-bit PCM source file.
            var bytes = System.IO.File.ReadAllBytes(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath), ClipPath));
            Assert.AreEqual((byte)'d', bytes[36], "canonical 44 byte WAV header");
            var data = new float[(bytes.Length - 44) / 2];
            for (int i = 0; i < data.Length; i++) data[i] = System.BitConverter.ToInt16(bytes, 44 + i * 2) / 32768f;
            float biggestStep = 0f, peak = 0f;
            for (int i = 1; i < data.Length; i++)
            {
                biggestStep = Mathf.Max(biggestStep, Mathf.Abs(data[i] - data[i - 1]));
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            Assert.Greater(peak, 0.1f, "not silent");
            Assert.LessOrEqual(Mathf.Abs(data[0] - data[data.Length - 1]), biggestStep, "the jump from the last sample to the first is no bigger than any step inside the clip");
        }

        [Test]
        public void Spell_earth_shows_this_prefab_as_its_pickup_visual()
        {
            var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>(SpellPath);
            Assert.IsNotNull(spell, SpellPath);
            Assert.AreEqual(LoadPrefab(), spell.PickupVisual);
        }

        [Test]
        public void A_spell_pickup_holding_earth_shows_the_orb_and_hides_the_tinted_sphere()
        {
            var pickupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/Pickup_Spell.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pickupPrefab);
            _made.Add(go);
            var pickup = go.GetComponent<SpellPickup>();
            var earth = AssetDatabase.LoadAssetAtPath<SpellDefinition>(SpellPath);
            typeof(SpellPickup).GetField("spell", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(pickup, earth);

            pickup.Hold(earth);

            Assert.IsNotNull(pickup.ShownVisual);
            Assert.IsNotNull(pickup.ShownVisual.GetComponentInChildren<RockChunks>(true));
            Assert.IsNotNull(pickup.ShownVisual.GetComponentsInChildren<ParticleSystem>(true).FirstOrDefault(p => p.name == "Dust"));
            var tint = (Renderer)typeof(SpellPickup).GetField("tint", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(pickup);
            Assert.IsFalse(tint.enabled);
        }

        [Test]
        public void The_other_orbs_are_untouched_by_the_earth_assembly()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(WaterPrefabPath));
            Assert.IsNull(AssetDatabase.LoadAssetAtPath<GameObject>(WaterPrefabPath).GetComponentInChildren<RockChunks>(true));
        }
    }
}

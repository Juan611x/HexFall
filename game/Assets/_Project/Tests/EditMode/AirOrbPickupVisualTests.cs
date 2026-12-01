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
    // The air spell's pickup visual (Spell_Base fires Bolt_Air): the wind shield's sphere look (M_AirOrb), the shield's
    // travelling wind cords hugging the orb (WindCurrents run by AirOrbCurrents, no MagicShield), air motes swirling
    // round it (the shield's M_WindMote flipbook), a short pale teal light with a slow subtle pulse (FireOrbLight in
    // Pulse mode) and a quiet looping wind rush derived from the repo's CC0 air whoosh, assigned to Spell_Base so
    // SpellPickup shows it.
    public class AirOrbPickupVisualTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Pickups/PickupVisual_Air.prefab";
        private const string SpellPath = "Assets/_Project/Spells/Spell_Base.asset";
        private const string OrbMaterialPath = "Assets/_Project/VFX/AirOrb/Materials/M_AirOrb.mat";
        private const string CordMaterialPath = "Assets/_Project/VFX/WindShield/Materials/M_WindCurrent.mat";
        private const string MoteMaterialPath = "Assets/_Project/VFX/WindShield/Materials/M_WindMote.mat";
        private const string ClipPath = "Assets/ThirdParty/OpenGameArt/RubberduckRpgSfx/AirOrbWind.wav";
        private const string EarthPrefabPath = "Assets/_Project/Prefabs/Pickups/PickupVisual_Earth.prefab";
        private const string FirePrefabPath = "Assets/_Project/Prefabs/Pickups/PickupVisual_Fire.prefab";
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
        public void Prefab_has_the_air_orb_sphere_without_shadows()
        {
            var renderer = LoadPrefab().GetComponentsInChildren<MeshRenderer>(true)
                .FirstOrDefault(r => r.sharedMaterial == AssetDatabase.LoadAssetAtPath<Material>(OrbMaterialPath));
            Assert.IsNotNull(renderer, "a MeshRenderer with M_AirOrb");
            Assert.AreEqual("AirShield", renderer.GetComponent<MeshFilter>().sharedMesh.name);
            Assert.AreEqual(ShadowCastingMode.Off, renderer.shadowCastingMode);
            Assert.IsFalse(renderer.receiveShadows);
        }

        [Test]
        public void Prefab_has_wind_cords_hugging_the_orb_run_without_a_shield()
        {
            var prefab = LoadPrefab();
            var currents = prefab.GetComponentInChildren<WindCurrents>(true);
            Assert.IsNotNull(currents);
            var driver = prefab.GetComponentInChildren<AirOrbCurrents>(true);
            Assert.IsNotNull(driver);
            Assert.AreSame(currents, PrivateField(typeof(AirOrbCurrents), "currents").GetValue(driver));
            Assert.IsNull(prefab.GetComponentInChildren<MagicShield>(true), "no shield needed");

            var rings = (Renderer[])PrivateField(typeof(WindCurrents), "rings").GetValue(currents);
            Assert.That(rings.Length, Is.InRange(4, 8));
            var material = AssetDatabase.LoadAssetAtPath<Material>(CordMaterialPath);
            foreach (var r in rings)
            {
                Assert.AreEqual(material, r.sharedMaterial);
                Assert.AreEqual("AirCurrentRing", r.GetComponent<MeshFilter>().sharedMesh.name);
                Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode);
                Assert.IsFalse(r.receiveShadows);
                Assert.IsFalse(r.enabled, "hidden until a current fades in");
                Assert.IsTrue(r.transform.IsChildOf(currents.transform));
            }
            Assert.AreEqual(0.5f, (float)PrivateField(typeof(WindCurrents), "sphereRadius").GetValue(currents), 1e-4f, "wraps the unit AirShield sphere");
            Assert.AreEqual(Vector3.zero, currents.transform.localPosition, "centred on the orb");
            Assert.AreEqual(Vector3.one, currents.transform.localScale);
        }

        [Test]
        public void Prefab_cords_stay_inside_the_orb_height_band_and_short_lived()
        {
            var currents = LoadPrefab().GetComponentInChildren<WindCurrents>(true);
            Assert.GreaterOrEqual((float)PrivateField(typeof(WindCurrents), "minHeight").GetValue(currents), -0.9f);
            Assert.LessOrEqual((float)PrivateField(typeof(WindCurrents), "maxHeight").GetValue(currents), 0.9f);
            Assert.LessOrEqual((float)PrivateField(typeof(WindCurrents), "maxLifetime").GetValue(currents), 2f);
        }

        [Test]
        public void Prefab_has_air_motes_swirling_round_the_orb_with_the_shield_flipbook()
        {
            var motes = Particles(LoadPrefab(), "Motes");
            var main = motes.main;
            Assert.IsTrue(main.loop);
            Assert.AreEqual(ParticleSystemSimulationSpace.Local, main.simulationSpace, "they follow the bobbing orb");
            Assert.LessOrEqual(main.maxParticles, 30);
            Assert.That(motes.emission.rateOverTime.constant, Is.InRange(3f, 15f));
            Assert.LessOrEqual(main.startSize.constantMax, 0.12f, "small");
            Assert.AreEqual(ParticleSystemShapeType.Sphere, motes.shape.shapeType);
            Assert.That(motes.shape.radius, Is.InRange(0.5f, 0.7f), "around the orb surface");
            Assert.IsTrue(motes.velocityOverLifetime.enabled);
            Assert.AreNotEqual(0f, motes.velocityOverLifetime.orbitalY.constant, "swirls round the vertical axis");
            Assert.IsTrue(motes.colorOverLifetime.enabled, "fades in and out");
            Assert.IsTrue(motes.textureSheetAnimation.enabled, "random arc-fragment frame");
            Assert.AreEqual(4, motes.textureSheetAnimation.numTilesX);
            var renderer = motes.GetComponent<ParticleSystemRenderer>();
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Material>(MoteMaterialPath), renderer.sharedMaterial);
            Assert.AreEqual(ParticleSystemRenderMode.Billboard, renderer.renderMode);
            Assert.AreEqual(ShadowCastingMode.Off, renderer.shadowCastingMode);
        }

        [Test]
        public void Particle_velocity_curves_share_one_mode()
        {
            var v = Particles(LoadPrefab(), "Motes").velocityOverLifetime;
            Assert.IsTrue(v.enabled);
            Assert.AreEqual(v.x.mode, v.y.mode, "x/y");
            Assert.AreEqual(v.y.mode, v.z.mode, "y/z");
            Assert.AreEqual(v.orbitalX.mode, v.orbitalY.mode, "orbital x/y");
            Assert.AreEqual(v.orbitalY.mode, v.orbitalZ.mode, "orbital y/z");
            Assert.AreEqual(v.x.mode, v.orbitalY.mode, "linear and orbital agree");
        }

        [Test]
        public void Prefab_has_a_short_pale_teal_point_light_without_shadows_driven_by_a_slow_subtle_pulse()
        {
            var light = LoadPrefab().GetComponentInChildren<Light>(true);
            Assert.IsNotNull(light);
            Assert.AreEqual(LightType.Point, light.type);
            Assert.AreEqual(LightShadows.None, light.shadows);
            Assert.That(light.range, Is.InRange(1f, 4f), "short range");
            Assert.GreaterOrEqual(light.color.g, light.color.r, "teal: green above red");
            Assert.GreaterOrEqual(light.color.b, light.color.r, "teal: blue above red");
            Assert.Greater(light.color.r, 0.4f, "pale, not saturated");
            var driver = light.GetComponent<FireOrbLight>();
            Assert.IsNotNull(driver);
            Assert.AreSame(light, PrivateField(typeof(FireOrbLight), "target").GetValue(driver));
            Assert.AreEqual(FireOrbLight.Motion.Pulse, PrivateField(typeof(FireOrbLight), "motion").GetValue(driver));
            Assert.LessOrEqual((float)PrivateField(typeof(FireOrbLight), "depth").GetValue(driver), 0.2f, "subtle");
            Assert.LessOrEqual((float)PrivateField(typeof(FireOrbLight), "speed").GetValue(driver), 1f, "slow");
        }

        [Test]
        public void Prefab_loops_the_wind_quietly_in_3d_with_a_short_linear_rolloff()
        {
            var source = LoadPrefab().GetComponentInChildren<AudioSource>(true);
            Assert.IsNotNull(source);
            Assert.AreEqual("AirOrbWind", source.clip != null ? source.clip.name : null);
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
        public void The_wind_clip_is_a_mono_loop_that_closes_without_a_click()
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
        public void Spell_base_shows_this_prefab_as_its_pickup_visual()
        {
            var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>(SpellPath);
            Assert.IsNotNull(spell, SpellPath);
            Assert.AreEqual(LoadPrefab(), spell.PickupVisual);
        }

        [Test]
        public void A_spell_pickup_holding_base_shows_the_orb_and_hides_the_tinted_sphere()
        {
            var pickupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/Pickup_Spell.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pickupPrefab);
            _made.Add(go);
            var pickup = go.GetComponent<SpellPickup>();
            var air = AssetDatabase.LoadAssetAtPath<SpellDefinition>(SpellPath);
            typeof(SpellPickup).GetField("spell", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(pickup, air);

            pickup.Hold(air);

            Assert.IsNotNull(pickup.ShownVisual);
            Assert.IsNotNull(pickup.ShownVisual.GetComponentInChildren<AirOrbCurrents>(true));
            Assert.IsNotNull(pickup.ShownVisual.GetComponentsInChildren<ParticleSystem>(true).FirstOrDefault(p => p.name == "Motes"));
            var tint = (Renderer)typeof(SpellPickup).GetField("tint", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(pickup);
            Assert.IsFalse(tint.enabled);
        }

        [Test]
        public void The_other_orbs_and_the_shield_are_untouched_by_the_air_assembly()
        {
            foreach (var path in new[] { FirePrefabPath, WaterPrefabPath, EarthPrefabPath })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, path);
                Assert.IsNull(prefab.GetComponentInChildren<AirOrbCurrents>(true), path);
            }
            foreach (var name in new[] { "Spell_Fire", "Spell_Water", "Spell_Earth" })
            {
                var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>("Assets/_Project/Spells/" + name + ".asset");
                Assert.IsNotNull(spell.PickupVisual, name);
                Assert.AreNotEqual(LoadPrefab(), spell.PickupVisual, name);
            }
            var shield = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Characters/PlayerWizard.prefab");
            Assert.IsNull(shield.GetComponentInChildren<AirOrbCurrents>(true), "the shield keeps driving its currents through MagicShield");
            Assert.IsNotNull(shield.GetComponentInChildren<WindCurrents>(true));
        }
    }
}

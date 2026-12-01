using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using HexFall.Player.Spells;
using HexFall.World;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // A projectile's looping flight sound: one 3D looping source per clip layer, started on launch and stopped
    // when the flight finishes (hit or expiry). AudioSource.isPlaying is unreliable without an audio device,
    // so the tests read BoltFlightAudio.Active and the sources' configuration. The hit sounds a bolt requests
    // go through SpatialSfx.Requested, which is raised before anything plays.
    public class BoltFlightAudioTests
    {
        private readonly List<Object> _made = new List<Object>();
        private readonly List<(AudioClip clip, Vector3 position, float volume)> _requests =
            new List<(AudioClip, Vector3, float)>();
        private SoundSettingsState _savedSound;

        [SetUp]
        public void SetUp()
        {
            _requests.Clear();
            _savedSound = new PlayerPrefsSoundSettingsStore().Load();
            SetEffectsLevel(100);
            SpatialSfx.Requested += OnRequested;
        }

        [TearDown]
        public void TearDown()
        {
            SpatialSfx.Requested -= OnRequested;
            new PlayerPrefsSoundSettingsStore().Save(_savedSound);
            BoltPool.Clear();
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private void OnRequested(AudioClip clip, Vector3 position, float volume) => _requests.Add((clip, position, volume));

        private static void SetEffectsLevel(int level) =>
            new PlayerPrefsSoundSettingsStore().Save(new SoundSettingsState(false, SoundSettings.MaxLevel, false, level, false));

        private T Track<T>(T o) where T : Object
        {
            _made.Add(o);
            return o;
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(target, value);

        private AudioClip NewClip(string name) => Track(AudioClip.Create(name, 4800, 1, 48000, false));

        private static BoltFlightAudio.Layer Layer(AudioClip clip, float volume) =>
            new BoltFlightAudio.Layer { clip = clip, volume = volume };

        private BoltFlightAudio NewAudio(params BoltFlightAudio.Layer[] layers)
        {
            var audio = Track(new GameObject("Bolt")).AddComponent<BoltFlightAudio>();
            Set(audio, "layers", layers);
            return audio;
        }

        private static SpellDefinition.ProjectileSettings Short() => new SpellDefinition.ProjectileSettings
        {
            speed = 10f, weight = 0f, drag = 0f, curveDegreesPerSecond = 0f, sizeScale = 1f, lifetimeSeconds = 0.1f,
        };

        // A pooled-style bolt with a flight audio layer on the same object.
        private (Bolt bolt, BoltFlightAudio audio) NewBolt(params BoltFlightAudio.Layer[] layers)
        {
            var bolt = Track(new GameObject("Bolt")).AddComponent<Bolt>();
            bolt.PoolKey = Track(new GameObject("Prefab")).AddComponent<Bolt>();
            var audio = bolt.gameObject.AddComponent<BoltFlightAudio>();
            Set(audio, "layers", layers);
            return (bolt, audio);
        }

        // ---- The component ----

        [Test]
        public void EachClipLayerBecomesALoopingSpatialSource()
        {
            var a = NewClip("whoosh");
            var b = NewClip("flames");
            var audio = NewAudio(Layer(a, 0.5f), Layer(b, 0.25f));
            Set(audio, "minDistance", 3f);
            Set(audio, "maxDistance", 25f);

            audio.Play();

            Assert.AreEqual(2, audio.Sources.Count);
            Assert.AreSame(a, audio.Sources[0].clip);
            Assert.AreSame(b, audio.Sources[1].clip);
            foreach (var source in audio.Sources)
            {
                Assert.IsTrue(source.loop);
                Assert.IsFalse(source.playOnAwake);
                Assert.AreEqual(1f, source.spatialBlend, 0.0001f);
                Assert.AreEqual(AudioRolloffMode.Linear, source.rolloffMode);
                Assert.AreEqual(3f, source.minDistance, 0.0001f);
                Assert.AreEqual(25f, source.maxDistance, 0.0001f);
            }
            Assert.IsTrue(audio.Active);
        }

        [Test]
        public void TheDefaultDistancesAreTwoAndThirty()
        {
            var audio = NewAudio(Layer(NewClip("whoosh"), 1f));

            audio.Play();

            Assert.AreEqual(2f, audio.Sources[0].minDistance, 0.0001f);
            Assert.AreEqual(30f, audio.Sources[0].maxDistance, 0.0001f);
        }

        [Test]
        public void EachLayerVolumeIsScaledByTheEffectsLevel()
        {
            SetEffectsLevel(50);
            var audio = NewAudio(Layer(NewClip("whoosh"), 0.8f), Layer(NewClip("flames"), 0.4f));

            audio.Play();

            Assert.AreEqual(0.4f, audio.Sources[0].volume, 0.0001f);
            Assert.AreEqual(0.2f, audio.Sources[1].volume, 0.0001f);
        }

        [Test]
        public void TheEffectsLevelIsReadAgainOnEveryPlay()
        {
            var audio = NewAudio(Layer(NewClip("whoosh"), 0.8f));
            audio.Play();
            Assert.AreEqual(0.8f, audio.Sources[0].volume, 0.0001f, "setup: full level");
            audio.Stop();

            SetEffectsLevel(25);
            audio.Play();

            Assert.AreEqual(0.2f, audio.Sources[0].volume, 0.0001f);
        }

        [Test]
        public void ALayerWithoutAClipIsSkipped()
        {
            var clip = NewClip("whoosh");
            var audio = NewAudio(Layer(null, 1f), Layer(clip, 1f));

            audio.Play();

            Assert.AreEqual(1, audio.Sources.Count);
            Assert.AreSame(clip, audio.Sources[0].clip);
        }

        [Test]
        public void NoLayersMeansNoSourcesAndNoErrors()
        {
            var audio = NewAudio();

            Assert.DoesNotThrow(audio.Play);

            Assert.AreEqual(0, audio.Sources.Count);
            Assert.DoesNotThrow(audio.Stop);
        }

        [Test]
        public void PlayingTwiceDoesNotDuplicateTheSources()
        {
            var audio = NewAudio(Layer(NewClip("whoosh"), 1f), Layer(NewClip("flames"), 1f));

            audio.Play();
            audio.Stop();
            audio.Play();

            Assert.AreEqual(2, audio.Sources.Count);
            Assert.AreEqual(2, audio.GetComponents<AudioSource>().Length);
        }

        [Test]
        public void StopMakesItInactiveAndPlayMakesItActiveAgain()
        {
            var audio = NewAudio(Layer(NewClip("whoosh"), 1f));
            Assert.IsFalse(audio.Active, "nothing plays before the first launch");

            audio.Play();
            Assert.IsTrue(audio.Active);

            audio.Stop();
            Assert.IsFalse(audio.Active);

            audio.Play();
            Assert.IsTrue(audio.Active);
        }

        [Test]
        public void EachSourceStartsAtAnOffsetInsideItsClip()
        {
            var clip = NewClip("whoosh");
            var audio = NewAudio(Layer(clip, 1f));

            audio.Play();

            Assert.GreaterOrEqual(audio.Sources[0].time, 0f);
            Assert.Less(audio.Sources[0].time, clip.length);
        }

        [TestCase(10f, 0f, 0f)]
        [TestCase(10f, 0.5f, 5f)]
        [TestCase(10f, 1f, 0f)]
        [TestCase(0f, 0.7f, 0f)]
        public void TheStartOffsetIsARandomPointInsideTheClip(float length, float random, float expected)
        {
            Assert.AreEqual(expected, BoltFlightAudio.StartOffset(length, random), 0.0001f);
        }

        // ---- On the bolt ----

        [Test]
        public void ALaunchedBoltStartsItsFlightAudio()
        {
            var (bolt, audio) = NewBolt(Layer(NewClip("whoosh"), 1f));

            bolt.Launch(null, Vector3.forward, Short(), 1, null);

            Assert.IsTrue(audio.Active);
            Assert.AreEqual(1, audio.Sources.Count);
        }

        [Test]
        public void TheFlightAudioStopsWhenTheFlightExpires()
        {
            var (bolt, audio) = NewBolt(Layer(NewClip("whoosh"), 1f));
            bolt.Launch(null, Vector3.forward, Short(), 1, null);

            bolt.Advance(0.2f);
            Assert.IsTrue(audio.Active, "still flying");
            bolt.Advance(0.01f);

            Assert.IsFalse(audio.Active);
        }

        [Test]
        public void TheFlightAudioStopsWhenTheBoltHitsSomething()
        {
            var wall = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            wall.transform.position = new Vector3(0f, 0f, 2f);
            Physics.SyncTransforms();
            var (bolt, audio) = NewBolt(Layer(NewClip("whoosh"), 1f));
            bolt.Launch(null, Vector3.forward, new SpellDefinition.ProjectileSettings
            {
                speed = 30f, weight = 0f, drag = 0f, curveDegreesPerSecond = 0f, sizeScale = 1f, lifetimeSeconds = 3f,
            }, 1, null);

            bolt.Advance(0.1f);

            Assert.IsFalse(audio.Active);
        }

        [Test]
        public void ARelaunchedBoltPlaysItsFlightAudioAgainWithoutNewSources()
        {
            var (bolt, audio) = NewBolt(Layer(NewClip("whoosh"), 1f));
            bolt.Launch(null, Vector3.forward, Short(), 1, null);
            bolt.Advance(0.2f);
            bolt.Advance(0.01f);
            Assert.IsFalse(audio.Active, "setup: the first flight ended");

            bolt.Launch(null, Vector3.forward, Short(), 1, null);

            Assert.IsTrue(audio.Active);
            Assert.AreEqual(1, audio.Sources.Count);
        }

        [Test]
        public void ABoltWithoutFlightAudioStillLaunchesAndFlies()
        {
            var bolt = Track(new GameObject("Bolt")).AddComponent<Bolt>();
            bolt.PoolKey = Track(new GameObject("Prefab")).AddComponent<Bolt>();

            Assert.DoesNotThrow(() => bolt.Launch(null, Vector3.forward, Short(), 1, null));
            var from = bolt.transform.position;
            bolt.Advance(0.05f);

            Assert.AreNotEqual(from, bolt.transform.position);
            Assert.DoesNotThrow(() =>
            {
                bolt.Advance(0.2f);
                bolt.Advance(0.01f);
            });
        }

        // ---- Hit sounds through SpatialSfx ----

        private sealed class Target : MonoBehaviour, IDamageable
        {
            public void TakeHit(HitInfo hit) { }
        }

        private SpellDefinition NewSpell(SpellDefinition.SpellEffects effects)
        {
            var spell = Track(ScriptableObject.CreateInstance<SpellDefinition>());
            Set(spell, "effects", effects);
            return spell;
        }

        private GameObject NewBlock(bool damageable)
        {
            var go = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            go.transform.position = new Vector3(0f, 0f, 2f);
            Physics.SyncTransforms();
            if (damageable) go.AddComponent<Target>();
            return go;
        }

        private (Bolt bolt, BoltFlightAudio audio) Fire(SpellDefinition spell)
        {
            var made = NewBolt();
            made.bolt.Launch(null, Vector3.forward, new SpellDefinition.ProjectileSettings
            {
                speed = 30f, weight = 0f, drag = 0f, curveDegreesPerSecond = 0f, sizeScale = 1f, lifetimeSeconds = 3f,
            }, 1, spell);
            made.bolt.Advance(0.1f);
            return made;
        }

        [Test]
        public void AHitOnADamageableTargetRequestsTheSpellsEnemyHitClip()
        {
            NewBlock(damageable: true);
            var enemy = NewClip("enemyHit");
            var spell = NewSpell(new SpellDefinition.SpellEffects { enemyHitClip = enemy, surfaceHitClip = NewClip("surfaceHit"), hitVolume = 0.6f });

            Fire(spell);

            Assert.AreEqual(1, _requests.Count);
            Assert.AreSame(enemy, _requests[0].clip);
            Assert.AreEqual(1.5f, _requests[0].position.z, 0.05f, "heard where it lands");
        }

        [Test]
        public void AHitOnTheWorldRequestsTheSpellsSurfaceHitClip()
        {
            NewBlock(damageable: false);
            var surface = NewClip("surfaceHit");
            var spell = NewSpell(new SpellDefinition.SpellEffects { enemyHitClip = NewClip("enemyHit"), surfaceHitClip = surface, hitVolume = 0.6f });

            Fire(spell);

            Assert.AreEqual(1, _requests.Count);
            Assert.AreSame(surface, _requests[0].clip);
        }

        [Test]
        public void TheEffectsLevelIsAppliedOnlyByTheSpatialPlayerNotByTheBolt()
        {
            SetEffectsLevel(50);
            NewBlock(damageable: true);
            var spell = NewSpell(new SpellDefinition.SpellEffects { enemyHitClip = NewClip("enemyHit"), hitVolume = 0.6f });

            Fire(spell);

            Assert.AreEqual(0.6f, _requests[0].volume, 0.0001f, "SpatialSfx.Play scales it once when it plays");
        }

        [Test]
        public void ASpellWithoutHitClipsFallsBackToTheBoltsOwnImpactClip()
        {
            NewBlock(damageable: false);
            var clip = NewClip("impact");
            var (bolt, _) = NewBolt();
            Set(bolt, "impactClip", clip);
            Set(bolt, "impactVolume", 0.7f);
            bolt.Launch(null, Vector3.forward, new SpellDefinition.ProjectileSettings
            {
                speed = 30f, weight = 0f, drag = 0f, curveDegreesPerSecond = 0f, sizeScale = 1f, lifetimeSeconds = 3f,
            }, 1, NewSpell(default));

            bolt.Advance(0.1f);

            Assert.AreEqual(1, _requests.Count);
            Assert.AreSame(clip, _requests[0].clip);
            Assert.AreEqual(0.7f, _requests[0].volume, 0.0001f);
        }

        [Test]
        public void ABoltWithNoSpellPlaysItsOwnImpactClipForAnyHit()
        {
            NewBlock(damageable: true);
            var clip = NewClip("impact");
            var (bolt, _) = NewBolt();
            Set(bolt, "impactClip", clip);
            bolt.Launch(null, Vector3.forward, new SpellDefinition.ProjectileSettings
            {
                speed = 30f, weight = 0f, drag = 0f, curveDegreesPerSecond = 0f, sizeScale = 1f, lifetimeSeconds = 3f,
            }, 1, null);

            bolt.Advance(0.1f);

            Assert.AreEqual(1, _requests.Count);
            Assert.AreSame(clip, _requests[0].clip);
        }

        [Test]
        public void AHitWithNoClipAnywhereIsSilent()
        {
            NewBlock(damageable: false);

            Fire(NewSpell(default));

            Assert.IsEmpty(_requests);
        }
    }
}

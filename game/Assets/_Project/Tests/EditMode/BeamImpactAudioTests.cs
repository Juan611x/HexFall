using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // The water beam's impact: a loop at the beam end that follows what the beam touches. The spell's enemy
    // clip while it is on a damageable target, its surface clip on any other surface, silence on nothing.
    // AudioSource.isPlaying is unreliable without an audio device, so the tests read BeamImpactAudio.Active,
    // CurrentClip and Starts (how many times a loop was actually started) and the source's configuration.
    public class BeamImpactAudioTests
    {
        private readonly List<Object> _made = new List<Object>();
        private SoundSettingsState _savedSound;
        private AudioClip _enemy;
        private AudioClip _surface;

        private T Track<T>(T o) where T : Object
        {
            _made.Add(o);
            return o;
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(target, value);

        private static void SetEffectsLevel(int level) =>
            new PlayerPrefsSoundSettingsStore().Save(new SoundSettingsState(false, SoundSettings.MaxLevel, false, level, false));

        private AudioClip NewClip(string name) => Track(AudioClip.Create(name, 4800, 1, 48000, false));

        [SetUp]
        public void SetUp()
        {
            _savedSound = new PlayerPrefsSoundSettingsStore().Load();
            SetEffectsLevel(100);
            _enemy = NewClip("enemyHit");
            _surface = NewClip("surfaceHit");
        }

        [TearDown]
        public void TearDown()
        {
            new PlayerPrefsSoundSettingsStore().Save(_savedSound);
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private SpellDefinition.SpellEffects Effects(float hitVolume = 1f) => new SpellDefinition.SpellEffects
        {
            enemyHitClip = _enemy, surfaceHitClip = _surface, hitVolume = hitVolume,
        };

        private BeamImpactAudio NewImpact() => Track(new GameObject("Impact")).AddComponent<BeamImpactAudio>();

        // ---- The component ----

        [Test]
        public void ADamageableTargetPlaysTheEnemyHitClip()
        {
            var impact = NewImpact();

            impact.Show(true, true, Vector3.zero, Effects());

            Assert.IsTrue(impact.Active);
            Assert.AreSame(_enemy, impact.CurrentClip);
            Assert.AreSame(_enemy, impact.Source.clip);
        }

        [Test]
        public void AnyOtherSurfacePlaysTheSurfaceHitClip()
        {
            var impact = NewImpact();

            impact.Show(true, false, Vector3.zero, Effects());

            Assert.IsTrue(impact.Active);
            Assert.AreSame(_surface, impact.CurrentClip);
        }

        [Test]
        public void HittingNothingIsSilent()
        {
            var impact = NewImpact();

            impact.Show(false, false, Vector3.zero, Effects());

            Assert.IsFalse(impact.Active);
            Assert.IsNull(impact.CurrentClip);
            Assert.AreEqual(0, impact.Starts);
        }

        [Test]
        public void LosingTheTargetStopsTheLoop()
        {
            var impact = NewImpact();
            impact.Show(true, true, Vector3.zero, Effects());

            impact.Show(false, false, Vector3.zero, Effects());

            Assert.IsFalse(impact.Active);
            Assert.IsNull(impact.CurrentClip);
        }

        [Test]
        public void ASpellWithoutAClipForThatCaseIsSilent()
        {
            var impact = NewImpact();
            var onlySurface = new SpellDefinition.SpellEffects { surfaceHitClip = _surface, hitVolume = 1f };
            var onlyEnemy = new SpellDefinition.SpellEffects { enemyHitClip = _enemy, hitVolume = 1f };

            impact.Show(true, true, Vector3.zero, onlySurface);
            Assert.IsFalse(impact.Active, "no enemy clip");
            impact.Show(true, false, Vector3.zero, onlyEnemy);
            Assert.IsFalse(impact.Active, "no surface clip");
            impact.Show(true, true, Vector3.zero, default);
            Assert.IsFalse(impact.Active, "no clips at all");
            Assert.AreEqual(0, impact.Starts);
        }

        [Test]
        public void ARunningLoopStopsWhenTheNewCaseHasNoClip()
        {
            var impact = NewImpact();
            impact.Show(true, false, Vector3.zero, Effects());

            impact.Show(true, true, Vector3.zero, new SpellDefinition.SpellEffects { surfaceHitClip = _surface, hitVolume = 1f });

            Assert.IsFalse(impact.Active);
            Assert.IsNull(impact.CurrentClip);
        }

        [Test]
        public void TheLoopMovesToTheImpactPoint()
        {
            var impact = NewImpact();
            impact.Show(true, false, new Vector3(1f, 2f, 3f), Effects());
            Assert.AreEqual(new Vector3(1f, 2f, 3f), impact.transform.position);

            impact.Show(true, false, new Vector3(4f, 5f, 6f), Effects());
            Assert.AreEqual(new Vector3(4f, 5f, 6f), impact.transform.position, "it follows the beam end while playing");
        }

        [Test]
        public void SwitchingBetweenTargetAndSurfaceSwapsTheClipAndStartsAgain()
        {
            var impact = NewImpact();
            impact.Show(true, false, Vector3.zero, Effects());
            Assert.AreEqual(1, impact.Starts);

            impact.Show(true, true, Vector3.zero, Effects());
            Assert.AreSame(_enemy, impact.CurrentClip);
            Assert.AreEqual(2, impact.Starts);

            impact.Show(true, false, Vector3.zero, Effects());
            Assert.AreSame(_surface, impact.CurrentClip);
            Assert.AreEqual(3, impact.Starts);
        }

        [Test]
        public void StayingOnTheSameKindKeepsTheLoopWithoutRestarting()
        {
            var impact = NewImpact();
            impact.Show(true, true, Vector3.zero, Effects());
            Assert.AreEqual(1, impact.Starts);

            impact.Show(true, true, new Vector3(0f, 0f, 1f), Effects());
            impact.Show(true, true, new Vector3(0f, 0f, 2f), Effects());

            Assert.AreEqual(1, impact.Starts);
            Assert.IsTrue(impact.Active);
        }

        [Test]
        public void ALoopStoppedByNoHitStartsAgainOnTheNextHit()
        {
            var impact = NewImpact();
            impact.Show(true, true, Vector3.zero, Effects());
            impact.Show(false, false, Vector3.zero, Effects());

            impact.Show(true, true, Vector3.zero, Effects());

            Assert.IsTrue(impact.Active);
            Assert.AreEqual(2, impact.Starts);
        }

        [Test]
        public void TheVolumeIsTheHitVolumeScaledByTheEffectsLevel()
        {
            SetEffectsLevel(50);
            var impact = NewImpact();

            impact.Show(true, true, Vector3.zero, Effects(0.8f));

            Assert.AreEqual(0.4f, impact.Source.volume, 0.0001f);
        }

        [Test]
        public void ASwappedClipReadsTheEffectsLevelAgain()
        {
            var impact = NewImpact();
            impact.Show(true, false, Vector3.zero, Effects(0.8f));
            Assert.AreEqual(0.8f, impact.Source.volume, 0.0001f, "setup: full level");

            SetEffectsLevel(25);
            impact.Show(true, true, Vector3.zero, Effects(0.8f));

            Assert.AreEqual(0.2f, impact.Source.volume, 0.0001f);
        }

        [Test]
        public void TheSourceIsALoopingLinear3DSourceWithTheDefaultDistances()
        {
            var impact = NewImpact();
            impact.Show(true, true, Vector3.zero, Effects());

            var source = impact.Source;
            Assert.IsTrue(source.loop);
            Assert.IsFalse(source.playOnAwake);
            Assert.AreEqual(1f, source.spatialBlend, 0.0001f);
            Assert.AreEqual(AudioRolloffMode.Linear, source.rolloffMode);
            Assert.AreEqual(2f, source.minDistance, 0.0001f);
            Assert.AreEqual(30f, source.maxDistance, 0.0001f);
        }

        [Test]
        public void TheSourceUsesTheConfiguredDistances()
        {
            var impact = NewImpact();
            Set(impact, "minDistance", 4f);
            Set(impact, "maxDistance", 40f);

            impact.Show(true, true, Vector3.zero, Effects());

            Assert.AreEqual(4f, impact.Source.minDistance, 0.0001f);
            Assert.AreEqual(40f, impact.Source.maxDistance, 0.0001f);
        }

        [Test]
        public void TheLoopStartsAtAnOffsetInsideTheClip()
        {
            var impact = NewImpact();

            impact.Show(true, true, Vector3.zero, Effects());

            Assert.GreaterOrEqual(impact.Source.time, 0f);
            Assert.Less(impact.Source.time, _enemy.length);
        }

        [Test]
        public void StopClearsTheLoop()
        {
            var impact = NewImpact();
            impact.Show(true, true, Vector3.zero, Effects());

            impact.Stop();

            Assert.IsFalse(impact.Active);
            Assert.IsNull(impact.CurrentClip);
        }

        [Test]
        public void StopBeforeAnythingPlayedDoesNotThrow()
        {
            var impact = NewImpact();

            Assert.DoesNotThrow(impact.Stop);
            Assert.IsFalse(impact.Active);
        }

        [Test]
        public void ShowAfterStopStartsTheLoopAgain()
        {
            var impact = NewImpact();
            impact.Show(true, true, Vector3.zero, Effects());
            impact.Stop();

            impact.Show(true, true, Vector3.zero, Effects());

            Assert.IsTrue(impact.Active);
            Assert.AreEqual(2, impact.Starts);
        }

        [Test]
        public void TheSourceIsBuiltOnceOnItsOwnObject()
        {
            var impact = NewImpact();
            impact.Show(true, true, Vector3.zero, Effects());
            var source = impact.Source;

            impact.Stop();
            impact.Show(true, false, Vector3.zero, Effects());

            Assert.AreSame(source, impact.Source);
            Assert.AreEqual(1, impact.GetComponentsInChildren<AudioSource>(true).Length);
        }

        // ---- On the beam ----

        private sealed class Target : MonoBehaviour, IDamageable
        {
            public void TakeHit(HitInfo hit) { }
        }

        private SpellBeam _beam;
        private BeamImpactAudio _impact;
        private GameObject _owner;

        private void BuildBeam(bool withImpact = true)
        {
            _owner = Track(new GameObject("Owner"));
            var go = Track(new GameObject("Beam"));
            var pivot = Track(new GameObject("Pivot")).transform;
            pivot.SetParent(go.transform, false);
            pivot.gameObject.SetActive(false);
            _beam = go.AddComponent<SpellBeam>();
            Set(_beam, "pivot", pivot);
            if (!withImpact) return;
            _impact = Track(new GameObject("BeamImpact")).AddComponent<BeamImpactAudio>();
            Set(_beam, "impactAudio", _impact);
        }

        private SpellDefinition NewSpell(SpellDefinition.SpellEffects effects)
        {
            var spell = Track(ScriptableObject.CreateInstance<SpellDefinition>());
            Set(spell, "effects", effects);
            Set(spell, "channel", new SpellDefinition.ChannelSettings
            {
                durationSeconds = 1.5f, ticksPerSecond = 10f, damagePerTick = 4, rangeMeters = 20f, cooldownPerChannelSecond = 0.6f,
            });
            return spell;
        }

        private GameObject Cube(Vector3 at, bool damageable)
        {
            var go = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            go.transform.position = at;
            if (damageable) go.AddComponent<Target>();
            Physics.SyncTransforms();
            return go;
        }

        private static readonly Vector3 Muzzle = Vector3.zero;
        private static readonly Vector3 Ahead = new Vector3(0f, 0f, 50f);

        [Test]
        public void ABeamOnADamageableTargetLoopsTheEnemyHitClipAtTheBeamEnd()
        {
            BuildBeam();
            Cube(new Vector3(0f, 0f, 5f), damageable: true); // near face at z 4.5
            _beam.Begin(_owner, NewSpell(Effects()));

            _beam.Refresh(Muzzle, Ahead);

            Assert.IsTrue(_impact.Active);
            Assert.AreSame(_enemy, _impact.CurrentClip);
            Assert.AreEqual(4.5f, _impact.transform.position.z, 0.01f);
        }

        [Test]
        public void ABeamOnAPlainSurfaceLoopsTheSurfaceHitClip()
        {
            BuildBeam();
            Cube(new Vector3(0f, 0f, 5f), damageable: false);
            _beam.Begin(_owner, NewSpell(Effects()));

            _beam.Refresh(Muzzle, Ahead);

            Assert.IsTrue(_impact.Active);
            Assert.AreSame(_surface, _impact.CurrentClip);
        }

        [Test]
        public void ABeamAimedAtNothingIsSilent()
        {
            BuildBeam();
            _beam.Begin(_owner, NewSpell(Effects()));

            _beam.Refresh(Muzzle, Ahead);

            Assert.IsFalse(_impact.Active);
        }

        [Test]
        public void TheImpactFollowsTheBeamFromASurfaceToATargetAndBackToNothing()
        {
            BuildBeam();
            var wall = Cube(new Vector3(0f, 0f, 5f), damageable: false);
            _beam.Begin(_owner, NewSpell(Effects()));
            _beam.Refresh(Muzzle, Ahead);
            Assert.AreSame(_surface, _impact.CurrentClip);

            Object.DestroyImmediate(wall);
            Cube(new Vector3(0f, 0f, 8f), damageable: true);
            _beam.Refresh(Muzzle, Ahead);
            Assert.AreSame(_enemy, _impact.CurrentClip);
            Assert.AreEqual(7.5f, _impact.transform.position.z, 0.01f);

            _beam.Refresh(Muzzle, new Vector3(0f, 50f, 0f));
            Assert.IsFalse(_impact.Active);
        }

        [Test]
        public void RefreshingTheSameTargetDoesNotRestartTheLoop()
        {
            BuildBeam();
            Cube(new Vector3(0f, 0f, 5f), damageable: true);
            _beam.Begin(_owner, NewSpell(Effects()));

            _beam.Refresh(Muzzle, Ahead);
            _beam.Refresh(Muzzle, Ahead);
            _beam.Refresh(Muzzle, Ahead);

            Assert.AreEqual(1, _impact.Starts);
        }

        [Test]
        public void EndingTheBeamStopsTheImpact()
        {
            BuildBeam();
            Cube(new Vector3(0f, 0f, 5f), damageable: true);
            _beam.Begin(_owner, NewSpell(Effects()));
            _beam.Refresh(Muzzle, Ahead);
            Assert.IsTrue(_impact.Active, "setup: it was playing");

            _beam.End();

            Assert.IsFalse(_impact.Active);
        }

        [Test]
        public void DisablingTheBeamMidChannelStopsTheImpact()
        {
            BuildBeam();
            Cube(new Vector3(0f, 0f, 5f), damageable: true);
            _beam.Begin(_owner, NewSpell(Effects()));
            _beam.Refresh(Muzzle, Ahead);

            // EditMode does not send OnDisable to plain MonoBehaviours, so it is invoked directly.
            Assert.DoesNotThrow(() =>
                typeof(SpellBeam).GetMethod("OnDisable", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_beam, null));

            Assert.IsFalse(_impact.Active);
        }

        [Test]
        public void ABeamWithoutImpactAudioStillRefreshesAndEnds()
        {
            BuildBeam(withImpact: false);
            Cube(new Vector3(0f, 0f, 5f), damageable: true);
            _beam.Begin(_owner, NewSpell(Effects()));

            Assert.DoesNotThrow(() => _beam.Refresh(Muzzle, Ahead));
            Assert.AreEqual(4.5f, _beam.Length, 0.01f);
            Assert.DoesNotThrow(() => _beam.End());
        }

        [Test]
        public void ABeamWithNoSpellIsSilent()
        {
            BuildBeam();
            Cube(new Vector3(0f, 0f, 5f), damageable: true);

            Assert.DoesNotThrow(() => _beam.Refresh(Muzzle, Ahead));

            Assert.IsFalse(_impact.Active);
        }
    }
}

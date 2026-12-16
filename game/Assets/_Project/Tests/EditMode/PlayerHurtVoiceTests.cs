using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The wizard's grunt: reacts to the local damage feed, one grunt per burst, clips alternating.
    // EditMode does not run Awake/OnEnable on AddComponent, so the lifecycle is driven by hand.
    public class PlayerHurtVoiceTests
    {
        private readonly List<AudioClip> _grunts = new List<AudioClip>();
        private GameObject _go;
        private PlayerHurtVoice _voice;
        private AudioClip _a;
        private AudioClip _b;

        [SetUp]
        public void SetUp()
        {
            _grunts.Clear();
            _a = AudioClip.Create("a", 100, 1, 8000, false);
            _b = AudioClip.Create("b", 100, 1, 8000, false);
            _go = new GameObject("Wizard");
            _voice = _go.AddComponent<PlayerHurtVoice>();
            Set("clips", new[] { _a, _b });
            // Time.time barely moves inside a test, so a zero window makes every damaging hit grunt.
            Set("quietSeconds", 0f);
            _voice.Grunted += _grunts.Add;
        }

        [TearDown]
        public void TearDown()
        {
            Invoke("OnDisable");
            Object.DestroyImmediate(_go);
            Object.DestroyImmediate(_a);
            Object.DestroyImmediate(_b);
        }

        private void Set(string field, object value) =>
            typeof(PlayerHurtVoice).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_voice, value);

        private void Invoke(string method) =>
            typeof(PlayerHurtVoice).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_voice, null);

        private void Enable()
        {
            Invoke("Awake");
            Invoke("OnEnable");
        }

        private static LocalDamage Hit(int taken) => new LocalDamage(taken, ParryGrade.None, Vector3.zero, 100);

        [Test]
        public void Damage_that_got_through_makes_the_wizard_grunt()
        {
            Enable();
            LocalDamageFeed.Report(Hit(10));
            Assert.AreEqual(new[] { _a }, _grunts);
        }

        [Test]
        public void The_grunts_alternate()
        {
            Enable();
            LocalDamageFeed.Report(Hit(10));
            LocalDamageFeed.Report(Hit(10));
            LocalDamageFeed.Report(Hit(10));
            Assert.AreEqual(new[] { _a, _b, _a }, _grunts);
        }

        [Test]
        public void A_fully_absorbed_hit_is_silent()
        {
            Enable();
            LocalDamageFeed.Report(Hit(0));
            Assert.IsEmpty(_grunts);
        }

        [Test]
        public void A_burst_inside_the_quiet_window_grunts_once()
        {
            Set("quietSeconds", 60f);
            Enable();
            LocalDamageFeed.Report(Hit(2));
            LocalDamageFeed.Report(Hit(2));
            LocalDamageFeed.Report(Hit(2));
            Assert.AreEqual(1, _grunts.Count);
        }

        [Test]
        public void A_disabled_wizard_stays_silent()
        {
            Enable();
            Invoke("OnDisable");
            LocalDamageFeed.Report(Hit(10));
            Assert.IsEmpty(_grunts);
        }

        [Test]
        public void Without_clips_a_hit_is_silent_and_does_not_throw()
        {
            Set("clips", null);
            Enable();
            Assert.DoesNotThrow(() => LocalDamageFeed.Report(Hit(10)));
            Assert.IsEmpty(_grunts);
        }

        [Test]
        public void An_unassigned_clip_slot_is_skipped_without_throwing()
        {
            Set("clips", new AudioClip[] { null, _b });
            Enable();
            Assert.DoesNotThrow(() => LocalDamageFeed.Report(Hit(10)));
            Assert.IsEmpty(_grunts);
        }
    }
}

using System.Collections.Generic;
using HexFall.Player.Locomotion;
using HexFall.Player.Server;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The animator bridge's respawn-rise wiring, observed through a recording cross-fader instead of a real
    // Animator: which state it fades to, over how long, and what it ignores while the player rises.
    public class PlayerAnimatorBridgeTests
    {
        private sealed class RecordingFader : ICrossFader
        {
            public readonly List<(int Hash, float Seconds)> Fades = new List<(int, float)>();

            public void CrossFadeInFixedTime(int stateHash, float seconds) => Fades.Add((stateHash, seconds));
        }

        private const float CrossFade = 0.15f;
        private const float LandingFade = 0.1f;

        private GameObject _go;
        private PlayerAnimatorBridge _bridge;
        private RecordingFader _fader;
        private LocomotionMachine _machine;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("Bridge");
            _bridge = _go.AddComponent<PlayerAnimatorBridge>();
            _fader = new RecordingFader();
            _machine = new LocomotionMachine(new LocomotionSettings(), LocomotionStateId.Grounded);
            _bridge.Bind(_fader, _machine);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        private static int Hash(string stateName) => Animator.StringToHash(stateName);

        private static LocomotionSnapshot Snapshot(LocomotionStateId state, bool climbOverPhase = false, bool climbOverDrop = false) =>
            new LocomotionSnapshot(state, 0f, false, 0f, 1.8f, climbOverPhase, climbOverDrop, false);

        [Test]
        public void Rising_cross_fades_into_the_Rise_state()
        {
            _bridge.SetRising(true);

            Assert.AreEqual(1, _fader.Fades.Count);
            Assert.AreEqual(Hash("Rise"), _fader.Fades[0].Hash);
            Assert.AreEqual(CrossFade, _fader.Fades[0].Seconds, 1e-6f);
            Assert.IsTrue(_bridge.Rising);
        }

        [Test]
        public void The_stand_up_cue_fades_to_locomotion_over_the_stand_up_fade()
        {
            _bridge.SetRising(true);
            _fader.Fades.Clear();

            _bridge.AdvanceRise(RiseAnimation.DefaultHoldSeconds + 0.01f);

            Assert.AreEqual(1, _fader.Fades.Count);
            Assert.AreEqual(Hash("Idle Walk Run Blend"), _fader.Fades[0].Hash);
            Assert.AreEqual(RiseAnimation.DefaultStandUpFadeSeconds, _fader.Fades[0].Seconds, 1e-6f);
        }

        [Test]
        public void The_crouch_is_held_until_the_hold_has_passed()
        {
            _bridge.SetRising(true);
            _fader.Fades.Clear();

            _bridge.AdvanceRise(RiseAnimation.DefaultHoldSeconds - 0.1f);

            Assert.IsEmpty(_fader.Fades);
        }

        [Test]
        public void Locomotion_changes_are_not_shown_while_rising()
        {
            _bridge.SetRising(true);
            _fader.Fades.Clear();

            _machine.Mirror(Snapshot(LocomotionStateId.Fall));

            Assert.IsEmpty(_fader.Fades);
        }

        [Test]
        public void Locomotion_changes_are_shown_when_not_rising()
        {
            _machine.Mirror(Snapshot(LocomotionStateId.Fall));

            Assert.AreEqual(1, _fader.Fades.Count);
            Assert.AreEqual(Hash("InAir"), _fader.Fades[0].Hash);
            Assert.AreEqual(CrossFade, _fader.Fades[0].Seconds, 1e-6f);
        }

        [Test]
        public void The_climb_over_hop_is_not_faded_to_while_rising()
        {
            _machine.Mirror(Snapshot(LocomotionStateId.Climb, climbOverPhase: true));
            _fader.Fades.Clear();
            _bridge.SetRising(true);
            _fader.Fades.Clear();

            _bridge.ApplyClimbOverFade(_machine);

            Assert.IsEmpty(_fader.Fades);
        }

        [Test]
        public void The_climb_over_hop_is_faded_to_once_when_not_rising()
        {
            _machine.Mirror(Snapshot(LocomotionStateId.Climb, climbOverPhase: true));
            _fader.Fades.Clear();

            _bridge.ApplyClimbOverFade(_machine);
            _bridge.ApplyClimbOverFade(_machine);

            Assert.AreEqual(1, _fader.Fades.Count);
            Assert.AreEqual(Hash("Hop"), _fader.Fades[0].Hash);
        }

        [Test]
        public void Standing_up_shows_the_state_the_machine_is_in_not_always_locomotion()
        {
            _machine.Mirror(Snapshot(LocomotionStateId.Fall));
            _bridge.SetRising(true);
            _fader.Fades.Clear();

            _bridge.AdvanceRise(RiseAnimation.DefaultHoldSeconds + 0.01f);

            Assert.AreEqual(Hash("InAir"), _fader.Fades[0].Hash);
            Assert.AreEqual(RiseAnimation.DefaultStandUpFadeSeconds, _fader.Fades[0].Seconds, 1e-6f);
        }

        [Test]
        public void Ending_the_rise_while_crouched_stands_up_into_the_current_state()
        {
            _bridge.SetRising(true);
            _machine.Mirror(Snapshot(LocomotionStateId.Crouch));
            _fader.Fades.Clear();

            _bridge.SetRising(false);

            Assert.AreEqual(1, _fader.Fades.Count);
            Assert.AreEqual(Hash("Crouch"), _fader.Fades[0].Hash);
        }

        [Test]
        public void A_change_made_during_the_stand_up_fade_is_shown_when_the_rise_ends()
        {
            _bridge.SetRising(true);
            _bridge.AdvanceRise(RiseAnimation.DefaultHoldSeconds + 0.01f);
            _machine.Mirror(Snapshot(LocomotionStateId.Fall));
            _fader.Fades.Clear();

            _bridge.SetRising(false);

            Assert.AreEqual(1, _fader.Fades.Count);
            Assert.AreEqual(Hash("InAir"), _fader.Fades[0].Hash);
            Assert.AreEqual(CrossFade, _fader.Fades[0].Seconds, 1e-6f);
        }

        [Test]
        public void Ending_the_rise_with_nothing_changed_adds_no_fade()
        {
            _bridge.SetRising(true);
            _bridge.AdvanceRise(RiseAnimation.DefaultHoldSeconds + 0.01f);
            _fader.Fades.Clear();

            _bridge.SetRising(false);

            Assert.IsEmpty(_fader.Fades);
            Assert.IsFalse(_bridge.Rising);
        }

        [Test]
        public void Locomotion_changes_are_shown_again_once_the_rise_is_over()
        {
            _bridge.SetRising(true);
            _bridge.SetRising(false);
            _fader.Fades.Clear();

            _machine.Mirror(Snapshot(LocomotionStateId.Slide));

            Assert.AreEqual(1, _fader.Fades.Count);
            Assert.AreEqual(Hash("Slide"), _fader.Fades[0].Hash);
        }

        [Test]
        public void Dying_cross_fades_into_the_Death_state()
        {
            _bridge.SetDead(true);

            Assert.AreEqual(1, _fader.Fades.Count);
            Assert.AreEqual(Hash("Death"), _fader.Fades[0].Hash);
            Assert.AreEqual(CrossFade, _fader.Fades[0].Seconds, 1e-6f);
        }

        [Test]
        public void Locomotion_changes_are_not_shown_while_dead()
        {
            _bridge.SetDead(true);
            _fader.Fades.Clear();

            _machine.Mirror(Snapshot(LocomotionStateId.Fall));

            Assert.IsEmpty(_fader.Fades);
        }

        [Test]
        public void The_climb_over_hop_is_not_faded_to_while_dead()
        {
            _machine.Mirror(Snapshot(LocomotionStateId.Climb, climbOverPhase: true));
            _bridge.SetDead(true);
            _fader.Fades.Clear();

            _bridge.ApplyClimbOverFade(_machine);

            Assert.IsEmpty(_fader.Fades);
        }

        [Test]
        public void Dying_twice_fades_to_Death_once()
        {
            _bridge.SetDead(true);
            _bridge.SetDead(true);

            Assert.AreEqual(1, _fader.Fades.Count);
        }

        [Test]
        public void A_rise_that_starts_while_dead_fades_to_Rise()
        {
            _bridge.SetDead(true);
            _fader.Fades.Clear();

            _bridge.SetRising(true);

            Assert.AreEqual(1, _fader.Fades.Count);
            Assert.AreEqual(Hash("Rise"), _fader.Fades[0].Hash);
        }

        [Test]
        public void Leaving_death_during_the_rise_adds_no_fade()
        {
            _bridge.SetDead(true);
            _bridge.SetRising(true);
            _fader.Fades.Clear();

            _bridge.SetDead(false);

            Assert.IsEmpty(_fader.Fades);
            Assert.IsTrue(_bridge.Rising);
        }

        [Test]
        public void Leaving_death_without_a_rise_shows_the_current_locomotion_state()
        {
            _bridge.SetDead(true);
            _machine.Mirror(Snapshot(LocomotionStateId.Crouch));
            _fader.Fades.Clear();

            _bridge.SetDead(false);

            Assert.AreEqual(1, _fader.Fades.Count);
            Assert.AreEqual(Hash("Crouch"), _fader.Fades[0].Hash);
            Assert.AreEqual(CrossFade, _fader.Fades[0].Seconds, 1e-6f);
        }

        [Test]
        public void A_rise_cut_short_by_death_does_not_stand_the_body_back_up()
        {
            _bridge.SetRising(true);
            _bridge.SetDead(true);
            _fader.Fades.Clear();

            _bridge.SetRising(false);
            _bridge.AdvanceRise(RiseAnimation.DefaultHoldSeconds + 0.01f);

            Assert.IsEmpty(_fader.Fades);
        }

        [Test]
        public void Locomotion_changes_are_shown_again_once_alive()
        {
            _bridge.SetDead(true);
            _bridge.SetDead(false);
            _fader.Fades.Clear();

            _machine.Mirror(Snapshot(LocomotionStateId.Slide));

            Assert.AreEqual(1, _fader.Fades.Count);
            Assert.AreEqual(Hash("Slide"), _fader.Fades[0].Hash);
        }

        [Test]
        public void Tunables_longer_than_the_window_are_fitted_so_the_fade_used_is_the_fitted_one()
        {
            _bridge.ConfigureRise(5f, 5f);
            _bridge.SetRising(true);
            _fader.Fades.Clear();

            _bridge.AdvanceRise(RespawnRiseWindow.DefaultSeconds + 0.01f);

            RiseAnimation.Fit(5f, 5f, RespawnRiseWindow.DefaultSeconds, out _, out var fitFade);
            Assert.AreEqual(1, _fader.Fades.Count);
            Assert.AreEqual(fitFade, _fader.Fades[0].Seconds, 1e-6f);
            Assert.Less(_fader.Fades[0].Seconds, 5f, "never the raw tunable");
        }

        [Test]
        public void Tunables_changed_between_rises_apply_to_the_next_rise()
        {
            _bridge.SetRising(true);
            _bridge.SetRising(false);
            _bridge.ConfigureRise(0.2f, 0.3f);
            _bridge.SetRising(true);
            _fader.Fades.Clear();

            _bridge.AdvanceRise(0.19f);
            Assert.IsEmpty(_fader.Fades, "the new hold is 0.2 s");
            _bridge.AdvanceRise(0.02f);

            Assert.AreEqual(1, _fader.Fades.Count);
            Assert.AreEqual(0.3f, _fader.Fades[0].Seconds, 1e-6f, "the new fade, not the one cached at the first rise");
        }
    }
}

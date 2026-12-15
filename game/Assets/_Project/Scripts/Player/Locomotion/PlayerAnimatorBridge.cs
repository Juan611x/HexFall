using System;
using System.Collections.Generic;
using HexFall.Player.Server;
using UnityEngine;

namespace HexFall.Player.Locomotion
{
    // The one Animator call the bridge makes to change state; a seam so tests can record the cross-fades.
    internal interface ICrossFader
    {
        void CrossFadeInFixedTime(int stateHash, float seconds);
    }

    // Drives the Animator from the locomotion machine: cross-fades to the state chosen by
    // AnimatorStateSelector when the locomotion state changes and keeps the blend tree parameters
    // up to date every frame.
    [RequireComponent(typeof(Animator))]
    public sealed class PlayerAnimatorBridge : MonoBehaviour
    {
        [Serializable]
        private sealed class StateMapping
        {
            public string key;
            public string stateName;

            public StateMapping(string key, string stateName)
            {
                this.key = key;
                this.stateName = stateName;
            }
        }

        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int MotionSpeedId = Animator.StringToHash("MotionSpeed");
        private static readonly int GroundedId = Animator.StringToHash("Grounded");
        private static readonly int FreeFallId = Animator.StringToHash("FreeFall");
        private static readonly int JumpId = Animator.StringToHash("Jump");

        [SerializeField] private float crossFadeSeconds = 0.15f;
        [SerializeField] private float landingFadeSeconds = 0.1f;
        [SerializeField] private float hardLandingSpeed = 9f;
        [Header("Respawn rise")]
        [Tooltip("Seconds the wizard stays crouched after a respawn while the circle grows.")]
        [SerializeField] private float riseHoldSeconds = RiseAnimation.DefaultHoldSeconds;
        [Tooltip("Cross-fade from the crouch to standing. Hold plus fade must fit the rising window.")]
        [SerializeField] private float standUpFadeSeconds = RiseAnimation.DefaultStandUpFadeSeconds;
        [SerializeField] private StateMapping[] stateMappings =
        {
            new StateMapping(AnimatorStateSelector.Locomotion, "Idle Walk Run Blend"),
            new StateMapping(AnimatorStateSelector.JumpStart, "JumpStart"),
            new StateMapping(AnimatorStateSelector.InAir, "InAir"),
            new StateMapping(AnimatorStateSelector.JumpLand, "JumpLand"),
            new StateMapping(AnimatorStateSelector.Crouch, "Crouch"),
            new StateMapping(AnimatorStateSelector.Slide, "Slide"),
            new StateMapping(AnimatorStateSelector.Climb, "Climb"),
            new StateMapping(AnimatorStateSelector.Hop, "Hop"),
            new StateMapping(AnimatorStateSelector.HopLand, "HopLand"),
            new StateMapping(AnimatorStateSelector.Rise, "Rise"),
            new StateMapping(AnimatorStateSelector.Death, "Death"),
        };

        private sealed class AnimatorFader : ICrossFader
        {
            private readonly Animator _animator;

            public AnimatorFader(Animator animator) => _animator = animator;

            public void CrossFadeInFixedTime(int stateHash, float seconds) => _animator.CrossFadeInFixedTime(stateHash, seconds, 0);
        }

        private Animator _animator;
        private PlayerMotor _motor;
        private ICrossFader _fader;
        private float _fadeSeconds;
        private string _standingKey;
        private LocomotionMachine _subscribed;
        // Remembers the hop fade shown during the over phase of a climb over.
        private readonly ClimbOverFade _overFade = new ClimbOverFade();
        private RiseAnimation _rise;
        private bool _dead;

        // True while the player rises from its respawn circle (see SetRising).
        public bool Rising => _rise != null && _rise.Active;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _motor = GetComponent<PlayerMotor>();
        }

        // The motor creates its machine in Awake; subscribe here, and again in Start in case the
        // motor was enabled after this component.
        private void OnEnable() => Subscribe();

        private void Start() => Subscribe();

        private void OnDisable() => Unsubscribe();

        // The server's rising flag for this copy (owner or remote), fed by NetworkVitals; offline players never rise.
        // While it holds, the wizard shows the crouched Rise state, then fades to standing over standUpFadeSeconds;
        // locomotion changes of the machine are not shown until the rise is over.
        public void SetRising(bool rising)
        {
            // Each rise starts from the tunables as they are now, fitted to the window (never mid-rise).
            if (rising && (_rise == null || !_rise.Active))
            {
                RiseAnimation.Fit(riseHoldSeconds, standUpFadeSeconds, RespawnRiseWindow.DefaultSeconds, out var hold, out var fade);
                _rise = new RiseAnimation(hold);
                _fadeSeconds = fade;
            }
            if (_rise == null) return;
            var wasActive = _rise.Active;
            var cue = _rise.SetRising(rising);
            ApplyCue(cue);
            // A rise that ends while the stand-up is still fading: locomotion changes made meanwhile were held back.
            if (wasActive && !rising && cue == RiseCue.None) ReconcileLocomotion();
        }

        // The server's dead flag for this copy, fed by NetworkVitals. Dying cross-fades to the one-shot Death state, which
        // holds its last frame; while dead, locomotion changes and the climb-over fade are not shown. Coming back alive
        // hands over to the rise when one is active (revive always starts one), otherwise to the current locomotion state.
        public bool IsDead => _dead;

        public void SetDead(bool dead)
        {
            if (_dead == dead) return;
            _dead = dead;
            if (dead)
            {
                CrossFadeTo(AnimatorStateSelector.Death, crossFadeSeconds);
                return;
            }
            if (Rising) return;
            _standingKey = CurrentStateKey();
            CrossFadeTo(_standingKey, crossFadeSeconds);
        }

        private void OnValidate()
        {
            riseHoldSeconds = Mathf.Max(0f, riseHoldSeconds);
            standUpFadeSeconds = Mathf.Max(0f, standUpFadeSeconds);
        }

        private void ApplyCue(RiseCue cue)
        {
            if (cue == RiseCue.None) return;
            // A rise cut short by death must not stand the body back up over the death pose.
            if (_dead && cue != RiseCue.Crouch) return;
            if (cue == RiseCue.Crouch)
            {
                CrossFadeTo(AnimatorStateSelector.WhileRising(true, AnimatorStateSelector.Locomotion), crossFadeSeconds);
                return;
            }
            // Stand up into whatever the locomotion machine shows now (a remote copy may already be in the air).
            _standingKey = CurrentStateKey();
            CrossFadeTo(AnimatorStateSelector.WhileRising(false, _standingKey), _fadeSeconds);
        }

        // Fades to the current locomotion state when it differs from the one the stand-up faded to.
        private void ReconcileLocomotion()
        {
            if (_dead) return;
            var key = CurrentStateKey();
            if (key == _standingKey) return;
            _standingKey = key;
            CrossFadeTo(key, crossFadeSeconds);
        }

        // Selector key of the state the locomotion machine is in right now; Locomotion without a machine.
        private string CurrentStateKey()
        {
            var machine = _subscribed ?? _motor?.Machine;
            if (machine == null) return AnimatorStateSelector.Locomotion;
            var context = machine.Context;
            return AnimatorStateSelector.Current(machine.Current, context.ClimbOverPhase, context.ClimbOverDrop, context.PlanarSpeed);
        }

        private void CrossFadeTo(string key, float fade)
        {
            var stateName = StateNameFor(key);
            if (stateName == null)
            {
                Debug.LogWarning($"[PlayerAnimatorBridge] No animator state mapped for '{key}'.", this);
                return;
            }
            Fade(stateName, fade);
        }

        private void Fade(string stateName, float seconds)
        {
            if (_fader == null)
            {
                if (_animator == null) _animator = GetComponent<Animator>();
                if (_animator == null) return;
                _fader = new AnimatorFader(_animator);
            }
            _fader.CrossFadeInFixedTime(Animator.StringToHash(stateName), Mathf.Max(0f, seconds));
        }

        // Test seam: the rise tunables a prefab override would set.
        internal void ConfigureRise(float holdSeconds, float fadeSeconds)
        {
            riseHoldSeconds = holdSeconds;
            standUpFadeSeconds = fadeSeconds;
        }

        // Test seam: replaces the Animator and the observed locomotion machine.
        internal void Bind(ICrossFader fader, LocomotionMachine machine)
        {
            Unsubscribe();
            _fader = fader;
            _subscribed = machine;
            if (machine != null) machine.StateChanged += OnStateChanged;
        }

        // Advances the rise hold; Update feeds it the frame time.
        internal void AdvanceRise(float deltaTime)
        {
            if (_rise != null) ApplyCue(_rise.Tick(deltaTime));
        }

        // The climb clip ends before the over phase: hop over instead of holding the last climb frame.
        internal void ApplyClimbOverFade(LocomotionMachine machine)
        {
            if (_dead || Rising || !_overFade.ShouldFadeNow(machine.Current, machine.Context.ClimbOverPhase)) return;
            var overState = StateNameFor(AnimatorStateSelector.ForClimb(true));
            if (overState != null) Fade(overState, crossFadeSeconds);
        }

        private void Update()
        {
            AdvanceRise(Time.deltaTime);
            if (_motor == null || _motor.Machine == null) return;

            var machine = _motor.Machine;
            _animator.SetFloat(SpeedId, machine.Context.PlanarSpeed);
            _animator.SetFloat(MotionSpeedId, 1f);
            _animator.SetBool(GroundedId, _motor.IsGrounded);
            _animator.SetBool(FreeFallId, machine.Current == LocomotionStateId.Fall);
            _animator.SetBool(JumpId, machine.Current == LocomotionStateId.Jump);

            ApplyClimbOverFade(machine);
        }

        // Animator state names the controller must contain for the mapping to work.
        public IEnumerable<string> RequiredAnimatorStates()
        {
            foreach (var mapping in stateMappings) yield return mapping.stateName;
        }

        private void Subscribe()
        {
            if (_motor == null || _motor.Machine == null || _subscribed == _motor.Machine) return;
            Unsubscribe();
            _subscribed = _motor.Machine;
            _subscribed.StateChanged += OnStateChanged;
        }

        private void Unsubscribe()
        {
            if (_subscribed == null) return;
            _subscribed.StateChanged -= OnStateChanged;
            _subscribed = null;
        }

        private void OnStateChanged(LocomotionStateId from, LocomotionStateId to)
        {
            if (_dead || Rising) return;
            if (_overFade.SkipsStateFade(from, to)) return;

            var context = _subscribed.Context;
            var fromClimbOver = to == LocomotionStateId.Fall ? context.ClimbOverDrop : context.LandedFromClimbOver;
            var key = AnimatorStateSelector.For(to, from, context.LastLandingSpeed, context.PlanarSpeed, hardLandingSpeed, fromClimbOver);
            var stateName = StateNameFor(key);
            if (stateName == null)
            {
                Debug.LogWarning($"[PlayerAnimatorBridge] No animator state mapped for '{key}'.", this);
                return;
            }

            var fade = to == LocomotionStateId.Grounded ? landingFadeSeconds : crossFadeSeconds;
            Fade(stateName, fade);
        }

        // Animator state the given selector key cross-fades to, or null when it is not mapped.
        public string StateNameFor(string key)
        {
            foreach (var mapping in stateMappings)
            {
                if (mapping.key == key) return mapping.stateName;
            }
            return null;
        }
    }
}

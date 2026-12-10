using System;
using System.Collections.Generic;
using UnityEngine;

namespace HexFall.Player.Locomotion
{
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
        };

        private Animator _animator;
        private PlayerMotor _motor;
        private LocomotionMachine _subscribed;
        // Remembers the hop fade shown during the over phase of a climb over.
        private readonly ClimbOverFade _overFade = new ClimbOverFade();
        private RiseAnimation _rise;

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
            _rise ??= new RiseAnimation(riseHoldSeconds);
            ApplyCue(_rise.SetRising(rising));
        }

        private void ApplyCue(RiseCue cue)
        {
            if (cue == RiseCue.None) return;
            if (_animator == null) _animator = GetComponent<Animator>();
            if (cue == RiseCue.Crouch)
            {
                CrossFadeTo(AnimatorStateSelector.WhileRising(true, AnimatorStateSelector.Locomotion), crossFadeSeconds);
                return;
            }
            var standing = AnimatorStateSelector.WhileRising(false, AnimatorStateSelector.Locomotion);
            CrossFadeTo(standing, standUpFadeSeconds);
        }

        private void CrossFadeTo(string key, float fade)
        {
            var stateName = StateNameFor(key);
            if (stateName == null)
            {
                Debug.LogWarning($"[PlayerAnimatorBridge] No animator state mapped for '{key}'.", this);
                return;
            }
            if (_animator != null) _animator.CrossFadeInFixedTime(Animator.StringToHash(stateName), fade, 0);
        }

        private void Update()
        {
            if (_rise != null) ApplyCue(_rise.Tick(Time.deltaTime));
            if (_motor == null || _motor.Machine == null) return;

            var machine = _motor.Machine;
            _animator.SetFloat(SpeedId, machine.Context.PlanarSpeed);
            _animator.SetFloat(MotionSpeedId, 1f);
            _animator.SetBool(GroundedId, _motor.IsGrounded);
            _animator.SetBool(FreeFallId, machine.Current == LocomotionStateId.Fall);
            _animator.SetBool(JumpId, machine.Current == LocomotionStateId.Jump);

            // The climb clip ends before the over phase: hop over instead of holding the last climb frame.
            if (!Rising && _overFade.ShouldFadeNow(machine.Current, machine.Context.ClimbOverPhase))
            {
                var overState = StateNameFor(AnimatorStateSelector.ForClimb(true));
                if (overState != null) _animator.CrossFadeInFixedTime(Animator.StringToHash(overState), crossFadeSeconds, 0);
            }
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
            if (Rising) return;
            if (_overFade.SkipsStateFade(from, to)) return;

            var context = _motor.Machine.Context;
            var fromClimbOver = to == LocomotionStateId.Fall ? context.ClimbOverDrop : context.LandedFromClimbOver;
            var key = AnimatorStateSelector.For(to, from, context.LastLandingSpeed, context.PlanarSpeed, hardLandingSpeed, fromClimbOver);
            var stateName = StateNameFor(key);
            if (stateName == null)
            {
                Debug.LogWarning($"[PlayerAnimatorBridge] No animator state mapped for '{key}'.", this);
                return;
            }

            var fade = to == LocomotionStateId.Grounded ? landingFadeSeconds : crossFadeSeconds;
            _animator.CrossFadeInFixedTime(Animator.StringToHash(stateName), fade, 0);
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

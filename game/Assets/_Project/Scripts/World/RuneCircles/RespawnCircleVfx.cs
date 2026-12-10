using System;
using UnityEngine;

namespace HexFall.World.RuneCircles
{
    // The white rune circle of a respawn: visual only. Open grows it from nothing to its radius and raises Opened
    // once it is full; Close (or autoCloseAfter) shrinks it back, and when the shrink is done the object removes
    // itself, after the longest particle lifetime so the last rising sparks fade out instead of vanishing.
    // The root scale is the circle's size (the Circle quad is 2 m wide, so scale 1 is a 1 m radius), and the
    // particles scale with it (Hierarchy mode) but simulate in world space, so the effect stays where it was
    // placed. It never parents itself to anything: the caller places it and the player does not carry it.
    // Nothing here depends on Awake: Tick drives it, Update just feeds Tick.
    public sealed class RespawnCircleVfx : MonoBehaviour
    {
        [Tooltip("Radius of the open circle, in metres; sized so a wizard fits comfortably inside.")]
        [SerializeField] private float radius = 1.2f;
        [Tooltip("Seconds to grow from nothing to the full radius.")]
        [SerializeField] private float growSeconds = 0.5f;
        [Tooltip("Seconds to shrink from the full radius to nothing.")]
        [SerializeField] private float shrinkSeconds = 0.4f;
        [Tooltip("Seconds to stay open before closing by itself, counted from fully open; 0 keeps it open until Close is called.")]
        [SerializeField] private float autoCloseAfter;

        private RespawnCircleTimeline _timeline;
        private ParticleSystem[] _particles;
        private float _drainLeft;
        private bool _started;
        private bool _destroying;

        public float Radius => radius;
        public float GrowSeconds => growSeconds;
        public float ShrinkSeconds => shrinkSeconds;
        public float AutoCloseAfter => autoCloseAfter;
        public RespawnCirclePhase Phase => TheTimeline.Phase;

        // Seconds the object outlives its shrink so the last particles fade: longest lifetime / simulation speed.
        internal float DrainDelay
        {
            get
            {
                var delay = 0f;
                foreach (var particles in Particles)
                {
                    var main = particles.main;
                    delay = Mathf.Max(delay, RespawnCircleDrain.Delay(RespawnCircleDrain.MaxLifetime(main.startLifetime), main.simulationSpeed));
                }
                return delay;
            }
        }

        // Raised once, when the circle reaches its full radius.
        public event Action Opened;

        private RespawnCircleTimeline TheTimeline
        {
            get
            {
                if (_timeline != null) return _timeline;
                _timeline = new RespawnCircleTimeline(growSeconds, shrinkSeconds, autoCloseAfter);
                _timeline.Opened += () => Opened?.Invoke();
                return _timeline;
            }
        }

        private ParticleSystem[] Particles => _particles ??= GetComponentsInChildren<ParticleSystem>(true);

        // Applies to the next Open, and to a circle already growing or open: the hold is counted from fully open.
        public void SetAutoCloseAfter(float seconds)
        {
            autoCloseAfter = seconds;
            if (_timeline == null || _timeline.Phase == RespawnCirclePhase.Idle) _timeline = null;
            else _timeline.SetHold(seconds);
        }

        internal void Configure(float newRadius, float newGrowSeconds, float newShrinkSeconds, float newAutoCloseAfter)
        {
            radius = newRadius;
            growSeconds = newGrowSeconds;
            shrinkSeconds = newShrinkSeconds;
            autoCloseAfter = newAutoCloseAfter;
            _timeline = null;
        }

        private void Awake() => Apply();

        private void Update() => Tick(Time.deltaTime);

        // Starts growing; the particles start rising with the circle.
        public void Open()
        {
            if (TheTimeline.Phase != RespawnCirclePhase.Idle) return;
            TheTimeline.Open();
            _started = true;
            foreach (var particles in Particles) particles.Play(false);
        }

        // Starts shrinking (from the current size if it was still growing) and stops new particles.
        public void Close()
        {
            if (TheTimeline.Phase == RespawnCirclePhase.Shrinking || TheTimeline.Phase == RespawnCirclePhase.Done) return;
            TheTimeline.Close();
            StopEmitting();
            if (TheTimeline.Phase == RespawnCirclePhase.Done) Finish();
        }

        internal void Tick(float deltaTime)
        {
            if (_destroying)
            {
                if (!Application.isPlaying) Drain(deltaTime);
                return;
            }
            TheTimeline.Tick(deltaTime);
            Apply();
            if (TheTimeline.Phase == RespawnCirclePhase.Shrinking) StopEmitting();
            if (TheTimeline.Phase == RespawnCirclePhase.Done && _started) Finish();
        }

        private void Apply() => transform.localScale = Vector3.one * (radius * TheTimeline.Scale);

        private void StopEmitting()
        {
            foreach (var particles in Particles) particles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        private void Finish()
        {
            _destroying = true;
            StopEmitting();
            _drainLeft = DrainDelay;
            if (_drainLeft <= 0f) Remove();
            // In play mode the engine owns the removal, so a disabled component or object can never leak the circle;
            // edit mode has no engine timer, so Tick counts the delay down instead.
            else if (Application.isPlaying) Destroy(gameObject, _drainLeft);
        }

        private void Drain(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            _drainLeft -= deltaTime;
            if (_drainLeft <= 0f) Remove();
        }

        private void Remove()
        {
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }
    }
}

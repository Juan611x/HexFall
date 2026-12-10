using System;
using UnityEngine;

namespace HexFall.World.RuneCircles
{
    public enum RespawnCirclePhase
    {
        Idle,
        Growing,
        Open,
        Shrinking,
        Done
    }

    // The life of a respawn circle as a 0..1 scale: Idle until Open, grow with an ease, hold open at full
    // scale until Close, shrink with an ease, then Done (terminal). Closing while still growing shrinks from the
    // scale reached so far, and never raises Opened. An optional hold closes it by itself once it has been fully open
    // for that many seconds, counted from the exact moment it filled (the overshoot of the opening tick counts).
    // Pure: the owner feeds it time with Tick; negative steps are ignored.
    public sealed class RespawnCircleTimeline
    {
        private readonly float _growSeconds;
        private readonly float _shrinkSeconds;
        private float _elapsed;
        private float _shrinkFrom;
        private float _holdSeconds;
        private float _openSeconds;

        // holdSeconds <= 0 keeps the circle open until Close is called.
        public RespawnCircleTimeline(float growSeconds, float shrinkSeconds, float holdSeconds = 0f)
        {
            _holdSeconds = Mathf.Max(0f, holdSeconds);
            _growSeconds = Mathf.Max(0f, growSeconds);
            _shrinkSeconds = Mathf.Max(0f, shrinkSeconds);
        }

        public RespawnCirclePhase Phase { get; private set; } = RespawnCirclePhase.Idle;

        // Eased scale from 0 (closed) to 1 (fully open).
        public float Scale { get; private set; }

        // Raised once, on the tick that reaches full scale.
        public event Action Opened;

        // Changes the hold of a circle that may already be running; the time already spent fully open still counts,
        // and the new hold takes effect on the next Tick. holdSeconds <= 0 keeps it open until Close.
        public void SetHold(float holdSeconds) => _holdSeconds = Mathf.Max(0f, holdSeconds);

        public void Open()
        {
            if (Phase != RespawnCirclePhase.Idle) return;
            Phase = RespawnCirclePhase.Growing;
            _elapsed = 0f;
        }

        public void Close()
        {
            switch (Phase)
            {
                case RespawnCirclePhase.Idle:
                    Phase = RespawnCirclePhase.Done;
                    break;
                case RespawnCirclePhase.Growing:
                case RespawnCirclePhase.Open:
                    Phase = RespawnCirclePhase.Shrinking;
                    _shrinkFrom = Scale;
                    _elapsed = 0f;
                    break;
            }
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime < 0f) return;
            switch (Phase)
            {
                case RespawnCirclePhase.Growing:
                    _elapsed += deltaTime;
                    var grown = Progress(_growSeconds);
                    Scale = Smooth(grown);
                    if (grown < 1f) return;
                    Phase = RespawnCirclePhase.Open;
                    _openSeconds = Mathf.Max(0f, _elapsed - _growSeconds);
                    Opened?.Invoke();
                    CloseWhenHeldLongEnough();
                    break;
                case RespawnCirclePhase.Open:
                    _openSeconds += deltaTime;
                    CloseWhenHeldLongEnough();
                    break;
                case RespawnCirclePhase.Shrinking:
                    _elapsed += deltaTime;
                    var shrunk = Progress(_shrinkSeconds);
                    Scale = _shrinkFrom * (1f - Smooth(shrunk));
                    if (shrunk >= 1f)
                    {
                        Scale = 0f;
                        Phase = RespawnCirclePhase.Done;
                    }
                    break;
            }
        }

        private void CloseWhenHeldLongEnough()
        {
            if (_holdSeconds > 0f && Phase == RespawnCirclePhase.Open && _openSeconds >= _holdSeconds) Close();
        }

        private float Progress(float duration) => duration <= 0f ? 1f : Mathf.Clamp01(_elapsed / duration);

        private static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}

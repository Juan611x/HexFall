using System;

namespace HexFall.UI
{
    public enum TransitionPhase
    {
        Idle,
        // The screen fades in over the old scene.
        Covering,
        // Fully covered: the old scene goes away and the new one gets ready.
        Loading,
        // The screen fades out over the new scene.
        Revealing,
    }

    // When the loading screen covers, how full its circle is and when it lets go. Free of Unity's scenes so it can
    // be tested: the caller says how much is loaded and whether the scene can be shown.
    public sealed class SceneTransitionTimeline
    {
        public const float CoverSeconds = 0.25f;
        public const float RevealSeconds = 0.35f;
        // Long enough not to read as a flicker when the load is instant.
        public const float MinimumSeconds = 0.6f;
        // How fast the circle catches up with the load, in circles per second.
        public const float FillPerSecond = 2.5f;
        // Activating a scene freezes a frame; counting all of it would skip the fades and the minimum.
        public const float LongestStep = 0.1f;
        // A full circle means this side is ready, so a load that is not stops short of it.
        private const float NotReadyLimit = 0.95f;

        private float _coveredFor;

        public TransitionPhase Phase { get; private set; }
        public float Opacity { get; private set; }
        public float Progress { get; private set; }

        // Starts over from the current opacity; a cut covers at once.
        public void Begin(bool cut)
        {
            Progress = 0f;
            _coveredFor = 0f;
            if (cut) Opacity = 1f;
            Phase = Opacity >= 1f ? TransitionPhase.Loading : TransitionPhase.Covering;
        }

        // `onOthers`: everything here is ready and only other players are missing.
        public void Tick(float deltaSeconds, float loaded, bool ready, bool onOthers = false)
        {
            var delta = Math.Min(Math.Max(deltaSeconds, 0f), LongestStep);
            switch (Phase)
            {
                case TransitionPhase.Covering:
                    Opacity = Math.Min(1f, Opacity + delta / CoverSeconds);
                    if (Opacity >= 1f) Phase = TransitionPhase.Loading;
                    break;
                case TransitionPhase.Loading:
                    _coveredFor += delta;
                    var target = ready || onOthers ? 1f : Math.Min(loaded, NotReadyLimit);
                    if (target > Progress) Progress = Math.Min(target, Progress + delta * FillPerSecond);
                    if (ready && Progress >= 1f && _coveredFor >= MinimumSeconds) Phase = TransitionPhase.Revealing;
                    break;
                case TransitionPhase.Revealing:
                    Opacity = Math.Max(0f, Opacity - delta / RevealSeconds);
                    if (Opacity <= 0f) Phase = TransitionPhase.Idle;
                    break;
            }
        }
    }
}

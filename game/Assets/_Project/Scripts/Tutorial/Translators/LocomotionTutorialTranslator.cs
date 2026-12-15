using System;
using HexFall.Player.Locomotion;

namespace HexFall.Tutorial.Translators
{
    // Turns the local player's locomotion changes into tutorial signals: "jump" for a jump the player
    // pressed (a rune-circle launch is not one), "crouch" for standing -> crouch (a slide ending in a
    // crouch is not a press), "slide" for entering a slide, "climb_up" / "climb_over" for entering a
    // climb of that kind, and "move" from Tick: the planar speed times the delta, in metres. Speed is
    // used rather than position changes so a teleport does not count as distance walked. The climb
    // script reports its own motion as planar speed, so a climb also adds to "move"; the tutorial
    // reads "move" before the climb step. Meant for the local, simulating player only: Mirror copies
    // do not run state Enter, so the launch flag and the climb kind it reads are not mirrored.
    public sealed class LocomotionTutorialTranslator : IDisposable
    {
        public const string JumpSignal = "jump";
        public const string CrouchSignal = "crouch";
        public const string SlideSignal = "slide";
        public const string MoveSignal = "move";
        public const string ClimbUpSignal = "climb_up";
        public const string ClimbOverSignal = "climb_over";

        private readonly LocomotionMachine _machine;
        private readonly ITutorialSignalSink _sink;
        private bool _disposed;

        public LocomotionTutorialTranslator(LocomotionMachine machine, ITutorialSignalSink sink)
        {
            _machine = machine ?? throw new ArgumentNullException(nameof(machine));
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _machine.StateChanged += OnStateChanged;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _machine.StateChanged -= OnStateChanged;
        }

        // Call once per frame (or fixed step) with the elapsed time.
        public void Tick(float deltaSeconds)
        {
            if (_disposed) return;
            var metres = _machine.Context.PlanarSpeed * deltaSeconds;
            if (float.IsNaN(metres) || float.IsInfinity(metres) || metres <= 0f) return;
            _sink.Raise(new TutorialSignal(MoveSignal, metres));
        }

        private void OnStateChanged(LocomotionStateId from, LocomotionStateId to)
        {
            switch (to)
            {
                case LocomotionStateId.Jump when !_machine.Context.JumpLaunched:
                    _sink.Raise(new TutorialSignal(JumpSignal));
                    break;
                case LocomotionStateId.Crouch when from == LocomotionStateId.Grounded:
                    _sink.Raise(new TutorialSignal(CrouchSignal));
                    break;
                case LocomotionStateId.Slide:
                    _sink.Raise(new TutorialSignal(SlideSignal));
                    break;
                case LocomotionStateId.Climb:
                    switch (_machine.Context.ClimbKind)
                    {
                        case ClimbKind.ClimbUp:
                            _sink.Raise(new TutorialSignal(ClimbUpSignal));
                            break;
                        case ClimbKind.ClimbOver:
                            _sink.Raise(new TutorialSignal(ClimbOverSignal));
                            break;
                    }
                    break;
            }
        }
    }
}

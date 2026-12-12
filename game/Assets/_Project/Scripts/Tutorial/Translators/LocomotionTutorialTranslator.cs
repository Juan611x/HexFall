using System;
using HexFall.Player.Locomotion;

namespace HexFall.Tutorial.Translators
{
    // Turns the local player's locomotion changes into tutorial signals: "jump" for a jump the player
    // pressed (a rune-circle launch is not one), "crouch" for standing -> crouch (a slide ending in a
    // crouch is not a press) and "slide" for entering a slide. Meant for the local, simulating player
    // only: Mirror copies do not run state Enter, so the launch flag it reads is not mirrored.
    public sealed class LocomotionTutorialTranslator : IDisposable
    {
        public const string JumpSignal = "jump";
        public const string CrouchSignal = "crouch";
        public const string SlideSignal = "slide";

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
            }
        }
    }
}

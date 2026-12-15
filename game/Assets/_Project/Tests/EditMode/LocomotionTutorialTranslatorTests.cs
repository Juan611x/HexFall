using System;
using System.Collections.Generic;
using HexFall.Player.Locomotion;
using HexFall.Tutorial;
using HexFall.Tutorial.Translators;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    public class LocomotionTutorialTranslatorTests
    {
        private const float Dt = 0.02f;

        private sealed class RecordingSink : ITutorialSignalSink
        {
            public readonly List<TutorialSignal> Signals = new List<TutorialSignal>();

            public void Raise(TutorialSignal signal) => Signals.Add(signal);
        }

        private static readonly GroundSense OnGround = new GroundSense(true);
        private static readonly GroundSense InAir = new GroundSense(false);

        private static PlayerIntent Idle() => new PlayerIntent(Vector2.zero, false, false, 0f);

        private static PlayerIntent PressJump() => new PlayerIntent(Vector2.zero, false, true, 0f);

        private static PlayerIntent PressCrouch(bool sprint = false) =>
            new PlayerIntent(sprint ? Vector2.up : Vector2.zero, sprint, false, 0f, true);

        private static LocomotionMachine MachineIn(LocomotionStateId state) =>
            new LocomotionMachine(new LocomotionSettings(), state);

        private static LocomotionMachine Sprinting()
        {
            var machine = MachineIn(LocomotionStateId.Grounded);
            for (var i = 0; i < 100; i++) machine.Tick(new PlayerIntent(Vector2.up, true, false, 0f), OnGround, Dt);
            return machine;
        }

        private static (LocomotionMachine machine, RecordingSink sink, LocomotionTutorialTranslator translator) Watch(LocomotionMachine machine)
        {
            var sink = new RecordingSink();
            return (machine, sink, new LocomotionTutorialTranslator(machine, sink));
        }

        private static void AssertSingle(RecordingSink sink, string id)
        {
            Assert.AreEqual(1, sink.Signals.Count);
            Assert.AreEqual(id, sink.Signals[0].Id);
            Assert.AreEqual(1f, sink.Signals[0].Amount, 0.0001f);
        }

        [Test]
        public void SignalIdsAreStable()
        {
            Assert.AreEqual("jump", LocomotionTutorialTranslator.JumpSignal);
            Assert.AreEqual("crouch", LocomotionTutorialTranslator.CrouchSignal);
            Assert.AreEqual("slide", LocomotionTutorialTranslator.SlideSignal);
        }

        [Test]
        public void JumpFromGroundedEmitsJump()
        {
            var (machine, sink, _) = Watch(MachineIn(LocomotionStateId.Grounded));

            machine.Tick(PressJump(), OnGround, Dt);

            Assert.AreEqual(LocomotionStateId.Jump, machine.Current);
            AssertSingle(sink, LocomotionTutorialTranslator.JumpSignal);
        }

        [Test]
        public void JumpFromCrouchEmitsJump()
        {
            var (machine, sink, _) = Watch(MachineIn(LocomotionStateId.Crouch));

            machine.Tick(PressJump(), OnGround, Dt);

            Assert.AreEqual(LocomotionStateId.Jump, machine.Current);
            AssertSingle(sink, LocomotionTutorialTranslator.JumpSignal);
        }

        [Test]
        public void JumpFromSlideEmitsJump()
        {
            var machine = Sprinting();
            machine.Tick(PressCrouch(true), OnGround, Dt);
            Assert.AreEqual(LocomotionStateId.Slide, machine.Current);
            var (_, sink, _) = Watch(machine);

            machine.Tick(PressJump(), OnGround, Dt);

            Assert.AreEqual(LocomotionStateId.Jump, machine.Current);
            AssertSingle(sink, LocomotionTutorialTranslator.JumpSignal);
        }

        [Test]
        public void LaunchEmitsNothing()
        {
            var (machine, sink, _) = Watch(MachineIn(LocomotionStateId.Grounded));

            machine.Launch(10f);

            Assert.AreEqual(LocomotionStateId.Jump, machine.Current);
            Assert.IsEmpty(sink.Signals);
        }

        [Test]
        public void AJumpAfterALaunchEmitsJump()
        {
            var machine = MachineIn(LocomotionStateId.Grounded);
            var (_, sink, _) = Watch(machine);
            machine.Launch(5f);
            for (var i = 0; i < 1000 && machine.Current != LocomotionStateId.Grounded; i++)
                machine.Tick(Idle(), new GroundSense(machine.Context.Velocity.y < 0f), Dt);
            for (var i = 0; i < 20; i++) machine.Tick(Idle(), OnGround, Dt);
            Assert.IsEmpty(sink.Signals);

            machine.Tick(PressJump(), OnGround, Dt);

            AssertSingle(sink, LocomotionTutorialTranslator.JumpSignal);
        }

        [Test]
        public void GroundedToCrouchEmitsCrouch()
        {
            var (machine, sink, _) = Watch(MachineIn(LocomotionStateId.Grounded));

            machine.Tick(PressCrouch(), OnGround, Dt);

            Assert.AreEqual(LocomotionStateId.Crouch, machine.Current);
            AssertSingle(sink, LocomotionTutorialTranslator.CrouchSignal);
        }

        [Test]
        public void EnteringSlideEmitsSlideOnly()
        {
            var (machine, sink, _) = Watch(Sprinting());

            machine.Tick(PressCrouch(true), OnGround, Dt);

            Assert.AreEqual(LocomotionStateId.Slide, machine.Current);
            AssertSingle(sink, LocomotionTutorialTranslator.SlideSignal);
        }

        [Test]
        public void ASlideEndingInCrouchEmitsNothing()
        {
            var machine = Sprinting();
            machine.Tick(PressCrouch(true), OnGround, Dt);
            var (_, sink, _) = Watch(machine);

            for (var i = 0; i < 500 && machine.Current == LocomotionStateId.Slide; i++)
                machine.Tick(Idle(), OnGround, Dt);

            Assert.AreEqual(LocomotionStateId.Crouch, machine.Current);
            Assert.IsEmpty(sink.Signals);
        }

        [Test]
        public void StandingUpFromCrouchEmitsNothing()
        {
            var (machine, sink, _) = Watch(MachineIn(LocomotionStateId.Crouch));

            machine.Tick(PressCrouch(), OnGround, Dt);

            Assert.AreEqual(LocomotionStateId.Grounded, machine.Current);
            Assert.IsEmpty(sink.Signals);
        }

        [Test]
        public void FallingAndLandingEmitNothing()
        {
            var (machine, sink, _) = Watch(MachineIn(LocomotionStateId.Grounded));

            for (var i = 0; i < 30; i++) machine.Tick(Idle(), InAir, Dt);
            Assert.AreEqual(LocomotionStateId.Fall, machine.Current);
            machine.Tick(Idle(), OnGround, Dt);

            Assert.AreEqual(LocomotionStateId.Grounded, machine.Current);
            Assert.IsEmpty(sink.Signals);
        }

        private static LedgeMeasurement Ledge(float depth) =>
            new LedgeMeasurement(true, 1f, new Vector3(0f, 1f, 1f), Vector3.forward, depth, 3f, true, 0f);

        private static void StartClimb(LocomotionMachine machine, float ledgeDepth)
        {
            machine.Context.Position = Vector3.zero;
            machine.Tick(new PlayerIntent(Vector2.up, false, true, 0f), new GroundSense(true, true, Ledge(ledgeDepth)), Dt);
        }

        [Test]
        public void MoveAndClimbSignalIdsAreStable()
        {
            Assert.AreEqual("move", LocomotionTutorialTranslator.MoveSignal);
            Assert.AreEqual("climb_up", LocomotionTutorialTranslator.ClimbUpSignal);
            Assert.AreEqual("climb_over", LocomotionTutorialTranslator.ClimbOverSignal);
        }

        [Test]
        public void ClimbingUpEmitsClimbUp()
        {
            var (machine, sink, _) = Watch(MachineIn(LocomotionStateId.Grounded));

            StartClimb(machine, 2f);

            Assert.AreEqual(LocomotionStateId.Climb, machine.Current);
            AssertSingle(sink, LocomotionTutorialTranslator.ClimbUpSignal);
        }

        [Test]
        public void ClimbingOverEmitsClimbOver()
        {
            var (machine, sink, _) = Watch(MachineIn(LocomotionStateId.Grounded));

            StartClimb(machine, 0.3f);

            Assert.AreEqual(LocomotionStateId.Climb, machine.Current);
            AssertSingle(sink, LocomotionTutorialTranslator.ClimbOverSignal);
        }

        [Test]
        public void LeavingTheClimbEmitsNothingMore()
        {
            var (machine, sink, _) = Watch(MachineIn(LocomotionStateId.Grounded));
            StartClimb(machine, 2f);

            for (var i = 0; i < 1000 && machine.Current == LocomotionStateId.Climb; i++)
            {
                machine.Tick(Idle(), OnGround, Dt);
                machine.Context.Position = machine.Context.ClimbTarget;
            }

            Assert.AreNotEqual(LocomotionStateId.Climb, machine.Current);
            AssertSingle(sink, LocomotionTutorialTranslator.ClimbUpSignal);
        }

        [Test]
        public void TickEmitsMoveWithSpeedTimesDelta()
        {
            var (machine, sink, translator) = Watch(MachineIn(LocomotionStateId.Grounded));
            machine.Context.PlanarSpeed = 5f;

            translator.Tick(0.1f);

            Assert.AreEqual(1, sink.Signals.Count);
            Assert.AreEqual(LocomotionTutorialTranslator.MoveSignal, sink.Signals[0].Id);
            Assert.AreEqual(0.5f, sink.Signals[0].Amount, 0.0001f);
        }

        [Test]
        public void TickWhileStandingStillEmitsNothing()
        {
            var (_, sink, translator) = Watch(MachineIn(LocomotionStateId.Grounded));

            translator.Tick(0.1f);

            Assert.IsEmpty(sink.Signals);
        }

        [TestCase(0f)]
        [TestCase(-0.1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void TickWithAnInvalidDeltaEmitsNothing(float delta)
        {
            var (machine, sink, translator) = Watch(MachineIn(LocomotionStateId.Grounded));
            machine.Context.PlanarSpeed = 5f;

            translator.Tick(delta);

            Assert.IsEmpty(sink.Signals);
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(-3f)]
        public void TickWithAnInvalidSpeedEmitsNothing(float speed)
        {
            var (machine, sink, translator) = Watch(MachineIn(LocomotionStateId.Grounded));
            machine.Context.PlanarSpeed = speed;

            translator.Tick(0.1f);

            Assert.IsEmpty(sink.Signals);
        }

        [Test]
        public void TickAfterDisposeEmitsNothing()
        {
            var (machine, sink, translator) = Watch(MachineIn(LocomotionStateId.Grounded));
            machine.Context.PlanarSpeed = 5f;
            translator.Dispose();

            translator.Tick(0.1f);

            Assert.IsEmpty(sink.Signals);
        }

        [Test]
        public void NothingIsEmittedAfterDispose()
        {
            var (machine, sink, translator) = Watch(MachineIn(LocomotionStateId.Grounded));
            translator.Dispose();

            machine.Tick(PressJump(), OnGround, Dt);

            Assert.IsEmpty(sink.Signals);
        }

        [Test]
        public void DisposeTwiceIsSafe()
        {
            var (_, _, translator) = Watch(MachineIn(LocomotionStateId.Grounded));

            translator.Dispose();

            Assert.DoesNotThrow(translator.Dispose);
        }

        [Test]
        public void NullArgumentsThrow()
        {
            Assert.Throws<ArgumentNullException>(() => new LocomotionTutorialTranslator(null, new RecordingSink()));
            Assert.Throws<ArgumentNullException>(() => new LocomotionTutorialTranslator(MachineIn(LocomotionStateId.Grounded), null));
        }
    }
}

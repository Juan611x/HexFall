using HexFall.Net;
using HexFall.Player.Locomotion;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // A body that ground-snaps down stairs moves down while claiming a grounded state: the server must
    // accept that as standing, not read it as a fall or a hover.
    public class MovementValidatorSnapTests
    {
        private sealed class StairsProbe : IGroundProbe
        {
            // Stairs descending along +z: rise 0.25 per 0.35 run, from y = 6.
            public GroundProbeResult Probe(Vector3 position)
            {
                var step = Mathf.Floor(Mathf.Max(0f, position.z) / 0.35f);
                return new GroundProbeResult(true, 6f - 0.25f * step);
            }
        }

        private static MovementLimits Limits() => MovementLimits.From(new LocomotionSettings(), new MovementTuning());

        [TestCase(LocomotionStateId.Grounded, 6f)]
        [TestCase(LocomotionStateId.Grounded, 3.5f)]
        [TestCase(LocomotionStateId.Crouch, 1.6f)]
        [TestCase(LocomotionStateId.Slide, 6f)]
        public void WalkingDownStairsOnTheGroundIsAcceptedEveryStep(LocomotionStateId state, float speed)
        {
            var validator = new MovementValidator(Limits(), new StairsProbe());
            var position = new Vector3(0f, 6f, 0f);
            var time = 0d;
            validator.Validate(position, time, state);

            // One sample per 50 ms; the body follows the stair line (a snapped body sits on the ground).
            var dt = 0.05f;
            for (var i = 0; i < 100; i++)
            {
                time += dt;
                var z = position.z + speed * dt;
                var y = 6f - 0.25f * Mathf.Floor(z / 0.35f);
                position = new Vector3(0f, y, z);

                var verdict = validator.Validate(position, time, state);

                Assert.IsTrue(verdict.Accepted, "sample " + i + " " + verdict.Violation);
            }
            Assert.Less(position.y, 6f - 5f);
        }

        [Test]
        public void AClaimedGroundedDropWithNoGroundUnderTheBodyStillCountsAsAirborne()
        {
            // A snap is not a license to sink: with nothing under the body the grounded claim is not confirmed.
            var validator = new MovementValidator(Limits(), new NoGroundProbe());
            var position = new Vector3(0f, 6f, 0f);
            validator.Validate(position, 0d, LocomotionStateId.Grounded);

            var rejected = false;
            var time = 0d;
            for (var i = 0; i < 100 && !rejected; i++)
            {
                time += 0.05d;
                position += new Vector3(0f, 0.2f, 0f);
                rejected = !validator.Validate(position, time, LocomotionStateId.Grounded).Accepted;
            }

            Assert.IsTrue(rejected);
        }

        private sealed class NoGroundProbe : IGroundProbe
        {
            public GroundProbeResult Probe(Vector3 position) => GroundProbeResult.None;
        }
    }
}

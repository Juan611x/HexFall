using HexFall.Player;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The upper-body recoil a hit causes: the torque of the hit about the point the torso bends around drives
    // three damped springs (pitch / yaw / roll in body space, degrees, Unity Euler signs: +x tips the top
    // forward, +y turns the right shoulder back).
    public class HitRecoilTests
    {
        // Body space: x right, y up, z forward. The torso bends around the lower spine, below the chest.
        private static readonly Vector3 Pivot = Vector3.zero;
        private static readonly Vector3 ChestCentre = new Vector3(0f, 0.4f, 0.15f);
        private static readonly Vector3 RightShoulder = new Vector3(0.2f, 0.45f, 0.1f);
        private static readonly Vector3 LeftShoulder = new Vector3(-0.2f, 0.45f, 0.1f);
        private static readonly Vector3 FromTheFront = Vector3.back;

        private const float Gain = 20f;
        private const float MaxImpulse = 2000f;
        private const float Frequency = 3f;
        private const float Damping = 0.5f;
        private const float MaxAngle = 25f;

        private static Vector3 Impulse(Vector3 point, Vector3 direction, int taken = 10) =>
            HitTorque.Impulse(point, Pivot, direction, taken, Gain, MaxImpulse);

        private static HitRecoil NewRecoil() => new HitRecoil(Frequency, Damping, MaxAngle);

        // Steps the recoil for `seconds` at a steady `fps`. A whole number of frames (no float time accumulation),
        // so every frame rate simulates exactly the same span.
        private static void Run(HitRecoil recoil, float seconds, float fps)
        {
            var frames = Mathf.RoundToInt(seconds * fps);
            var dt = seconds / frames;
            for (var i = 0; i < frames; i++) recoil.Step(dt);
        }

        [Test]
        public void A_hit_to_the_centre_of_the_chest_from_the_front_only_tips_the_torso_back()
        {
            var impulse = Impulse(ChestCentre, FromTheFront);

            Assert.Less(impulse.x, 0f, "pitch back (top of the torso moves backwards)");
            Assert.AreEqual(0f, impulse.y, 1e-5f, "no yaw");
            Assert.AreEqual(0f, impulse.z, 1e-5f, "no roll");
        }

        [Test]
        public void A_hit_to_the_right_shoulder_from_the_front_turns_the_right_shoulder_back()
        {
            var impulse = Impulse(RightShoulder, FromTheFront);

            Assert.Greater(impulse.y, 0f, "+yaw takes the right shoulder back");
            Assert.Less(impulse.x, 0f, "and the torso still tips back somewhat");
            Assert.Greater(Mathf.Abs(impulse.y), 0f);

            var rightShoulderAfter = Quaternion.Euler(0f, impulse.y, 0f) * RightShoulder;
            Assert.Less(rightShoulderAfter.z, RightShoulder.z, "the right shoulder really moves backwards");
        }

        [Test]
        public void The_left_shoulder_mirrors_the_right()
        {
            var right = Impulse(RightShoulder, FromTheFront);
            var left = Impulse(LeftShoulder, FromTheFront);

            Assert.AreEqual(right.x, left.x, 1e-5f, "same pitch");
            Assert.AreEqual(-right.y, left.y, 1e-5f, "opposite yaw");
            Assert.AreEqual(-right.z, left.z, 1e-5f, "opposite roll");
        }

        [Test]
        public void More_damage_kicks_harder_and_no_damage_does_not_kick()
        {
            Assert.AreEqual(Vector3.zero, Impulse(RightShoulder, FromTheFront, 0));
            Assert.AreEqual(Vector3.zero, Impulse(RightShoulder, FromTheFront, -3));

            var small = Impulse(RightShoulder, FromTheFront, 5).magnitude;
            var big = Impulse(RightShoulder, FromTheFront, 20).magnitude;
            Assert.Greater(small, 0f);
            Assert.Greater(big, small);
        }

        [Test]
        public void The_impulse_is_clamped_to_its_maximum()
        {
            var impulse = HitTorque.Impulse(RightShoulder, Pivot, FromTheFront, 100000, Gain, 300f);
            Assert.AreEqual(300f, impulse.magnitude, 1e-2f);
        }

        [Test]
        public void Bad_input_gives_no_kick()
        {
            var nan = new Vector3(float.NaN, 0f, 0f);
            Assert.AreEqual(Vector3.zero, HitTorque.Impulse(nan, Pivot, FromTheFront, 10, Gain, MaxImpulse));
            Assert.AreEqual(Vector3.zero, HitTorque.Impulse(RightShoulder, Pivot, nan, 10, Gain, MaxImpulse));
            Assert.AreEqual(Vector3.zero, HitTorque.Impulse(RightShoulder, Pivot, Vector3.zero, 10, Gain, MaxImpulse));
        }

        [Test]
        public void The_hit_travels_from_its_source_to_the_point_or_against_the_surface_normal()
        {
            var point = new Vector3(0f, 1f, 0f);
            var fromSource = HitTorque.Direction(point, Vector3.up, new Vector3(0f, 1f, 5f));
            Assert.That(Vector3.Distance(Vector3.back, fromSource), Is.LessThan(1e-5f));

            var fromNormal = HitTorque.Direction(point, new Vector3(0f, 0f, 2f), null);
            Assert.That(Vector3.Distance(Vector3.back, fromNormal), Is.LessThan(1e-5f));
        }

        [Test]
        public void A_kicked_recoil_springs_back_to_rest_with_a_bounded_overshoot()
        {
            var recoil = NewRecoil();
            recoil.Kick(new Vector3(0f, 120f, 0f));

            var peak = 0f;
            var overshoot = 0f;
            const float dt = 1f / 60f;
            for (var t = 0f; t < 3f; t += dt)
            {
                recoil.Step(dt);
                peak = Mathf.Max(peak, recoil.Angles.y);
                overshoot = Mathf.Max(overshoot, -recoil.Angles.y);
            }

            Assert.Greater(peak, 1f, "the kick turned the torso");
            Assert.Greater(overshoot, 0f, "it swings past rest once");
            Assert.Less(overshoot, peak * 0.35f, "but the swing back is bounded");
            Assert.AreEqual(0f, recoil.Angles.magnitude, 0.05f, "and it settles at rest");
            Assert.IsTrue(recoil.AtRest);
        }

        [Test]
        public void The_same_kick_looks_the_same_at_30_and_144_fps()
        {
            var at30 = NewRecoil();
            var at144 = NewRecoil();
            var kick = new Vector3(-80f, 120f, 30f);
            at30.Kick(kick);
            at144.Kick(kick);

            for (var i = 1; i <= 6; i++)
            {
                Run(at30, 0.1f, 30f);
                Run(at144, 0.1f, 144f);
                Assert.That(Vector3.Distance(at30.Angles, at144.Angles), Is.LessThan(0.5f), $"after {i * 0.1f:0.0} s");
            }
        }

        [Test]
        public void Repeated_hits_add_up_but_never_past_the_cap()
        {
            var recoil = NewRecoil();
            recoil.Kick(new Vector3(0f, 60f, 0f));
            recoil.Step(0.05f);
            var afterOne = recoil.Angles.y;

            var stacked = NewRecoil();
            stacked.Kick(new Vector3(0f, 60f, 0f));
            stacked.Kick(new Vector3(0f, 60f, 0f));
            stacked.Step(0.05f);
            Assert.Greater(stacked.Angles.y, afterOne, "two hits push further than one");

            var hammered = NewRecoil();
            for (var i = 0; i < 50; i++)
            {
                hammered.Kick(new Vector3(-2000f, 2000f, -2000f));
                hammered.Step(1f / 60f);
                Assert.LessOrEqual(Mathf.Abs(hammered.Angles.x), MaxAngle + 1e-4f);
                Assert.LessOrEqual(Mathf.Abs(hammered.Angles.y), MaxAngle + 1e-4f);
                Assert.LessOrEqual(Mathf.Abs(hammered.Angles.z), MaxAngle + 1e-4f);
            }
        }

        [Test]
        public void A_recoil_at_rest_stays_at_rest_and_ignores_bad_input()
        {
            var recoil = NewRecoil();
            Assert.IsTrue(recoil.AtRest);

            recoil.Kick(new Vector3(float.NaN, float.PositiveInfinity, 0f));
            recoil.Step(0.1f);
            recoil.Step(float.NaN);
            recoil.Step(-1f);

            Assert.AreEqual(Vector3.zero, recoil.Angles);
            Assert.IsTrue(recoil.AtRest);
        }

        [Test]
        public void A_long_frame_hitch_does_not_blow_up()
        {
            var recoil = NewRecoil();
            recoil.Kick(new Vector3(0f, 120f, 0f));
            recoil.Step(2f);

            Assert.IsFalse(float.IsNaN(recoil.Angles.y));
            Assert.LessOrEqual(Mathf.Abs(recoil.Angles.y), MaxAngle + 1e-4f);
        }

        [Test]
        public void Reset_puts_the_recoil_back_at_rest()
        {
            var recoil = NewRecoil();
            recoil.Kick(new Vector3(0f, 120f, 0f));
            recoil.Step(0.05f);

            recoil.Reset();

            Assert.AreEqual(Vector3.zero, recoil.Angles);
            Assert.IsTrue(recoil.AtRest);
        }
    }
}

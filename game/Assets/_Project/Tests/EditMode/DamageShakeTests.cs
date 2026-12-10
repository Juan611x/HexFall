using HexFall.Player;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // How hard the camera shakes for a hit: proportional to the share of max health taken, between a minimum
    // and a maximum amplitude, and none at all when nothing was taken.
    public class DamageShakeTests
    {
        private const float Min = 0.2f;
        private const float Max = 1.5f;

        [Test]
        public void Nothing_taken_does_not_shake()
        {
            Assert.AreEqual(0f, DamageShake.Amplitude(0, 100, Min, Max));
            Assert.AreEqual(0f, DamageShake.Amplitude(-5, 100, Min, Max));
        }

        [Test]
        public void Without_a_max_health_there_is_nothing_to_compare_against()
        {
            Assert.AreEqual(0f, DamageShake.Amplitude(10, 0, Min, Max));
            Assert.AreEqual(0f, DamageShake.Amplitude(10, -100, Min, Max));
        }

        [Test]
        public void A_tiny_hit_still_shakes_at_least_the_minimum()
        {
            Assert.GreaterOrEqual(DamageShake.Amplitude(1, 1000, Min, Max), Min);
        }

        [Test]
        public void Taking_the_whole_health_or_more_shakes_at_the_maximum()
        {
            Assert.AreEqual(Max, DamageShake.Amplitude(100, 100, Min, Max), 1e-5f);
            Assert.AreEqual(Max, DamageShake.Amplitude(500, 100, Min, Max), 1e-5f);
            Assert.AreEqual(Max, DamageShake.Amplitude(int.MaxValue, 100, Min, Max), 1e-5f);
        }

        [Test]
        public void More_damage_never_shakes_less()
        {
            var last = 0f;
            for (var taken = 1; taken <= 120; taken++)
            {
                var amplitude = DamageShake.Amplitude(taken, 100, Min, Max);
                Assert.GreaterOrEqual(amplitude, last, $"taken {taken}");
                last = amplitude;
            }
        }

        [Test]
        public void Half_the_health_is_halfway_between_the_limits()
        {
            Assert.AreEqual(Min + (Max - Min) * 0.5f, DamageShake.Amplitude(50, 100, Min, Max), 1e-5f);
        }

        [Test]
        public void Bad_limits_fall_back_to_a_sane_range()
        {
            Assert.IsFalse(float.IsNaN(DamageShake.Amplitude(10, 100, float.NaN, float.NaN)));
            var swapped = DamageShake.Amplitude(100, 100, Max, Min);
            Assert.AreEqual(Max, swapped, 1e-5f, "a maximum below the minimum is raised to the minimum");
            Assert.IsFalse(float.IsNaN(DamageShake.Amplitude(10, 100, float.NaN, float.PositiveInfinity)));
            Assert.GreaterOrEqual(DamageShake.Amplitude(10, 100, -3f, -1f), 0f, "never a negative amplitude");
        }

        [Test]
        public void The_push_goes_from_the_origin_towards_the_camera_scaled_by_the_amplitude()
        {
            var velocity = DamageShake.Velocity(new Vector3(0f, 0f, 10f), Vector3.zero, 2f);

            Assert.AreEqual(0f, velocity.x, 1e-5f);
            Assert.AreEqual(0f, velocity.y, 1e-5f);
            Assert.AreEqual(-2f, velocity.z, 1e-5f);
        }

        [Test]
        public void A_hit_from_the_camera_itself_pushes_down_instead_of_nowhere()
        {
            var velocity = DamageShake.Velocity(Vector3.one, Vector3.one, 2f);

            Assert.AreEqual(new Vector3(0f, -2f, 0f), velocity);
        }
    }
}

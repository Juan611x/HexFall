using HexFall.Net;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The adapter side of the server ground check: a physics query on the ground layers that ignores the
    // player's own colliders.
    public class PhysicsGroundProbeTests
    {
        private GameObject _floor;
        private GameObject _player;

        [SetUp]
        public void SetUp()
        {
            _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floor.transform.localScale = new Vector3(20f, 1f, 20f);
            _floor.transform.position = new Vector3(0f, -0.5f, 0f); // top at y = 0
            _player = new GameObject("Player");
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_floor);
            Object.DestroyImmediate(_player);
        }

        private PhysicsGroundProbe Probe() => new PhysicsGroundProbe(~0, _player.transform, 0.3f, new MovementTuning().groundContactTolerance);

        [Test]
        public void Reports_the_height_of_the_floor_under_the_body()
        {
            _player.transform.position = new Vector3(1f, 0.05f, 1f);

            var result = Probe().Probe(_player.transform.position);

            Assert.IsTrue(result.Hit);
            Assert.AreEqual(0f, result.GroundY, 0.01f);
        }

        [Test]
        public void Reports_no_ground_over_empty_space_or_far_above_the_floor()
        {
            Assert.IsFalse(Probe().Probe(new Vector3(100f, 0.05f, 0f)).Hit);
            Assert.IsFalse(Probe().Probe(new Vector3(0f, 8f, 0f)).Hit);
        }

        [Test]
        public void A_step_overlapping_the_start_sphere_is_ground_at_its_top()
        {
            // The step's top is 0.3 m above the position: the start sphere (0.5 above, radius 0.3) overlaps it.
            var step = GameObject.CreatePrimitive(PrimitiveType.Cube);
            step.transform.localScale = new Vector3(2f, 0.5f, 2f);
            step.transform.position = new Vector3(5f, 0.05f, 5f); // top at y = 0.3
            Physics.SyncTransforms();
            try
            {
                var result = Probe().Probe(new Vector3(5f, 0f, 5f));

                Assert.IsTrue(result.Hit, "the overlapped floor was missed");
                Assert.AreEqual(0.3f, result.GroundY, 0.02f);
            }
            finally { Object.DestroyImmediate(step); }
        }

        [Test]
        public void A_wall_touching_the_start_sphere_is_not_ground()
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.localScale = new Vector3(0.2f, 4f, 4f);
            wall.transform.position = new Vector3(50.35f, 2f, 0f); // beside the body, flush with its start sphere
            Physics.SyncTransforms();
            try
            {
                Assert.IsFalse(Probe().Probe(new Vector3(50f, 1.2f, 0f)).Hit);
            }
            finally { Object.DestroyImmediate(wall); }
        }

        [Test]
        public void The_probe_starts_from_the_feet_when_given_the_feet_offset()
        {
            // The pivot is 2 m above the floor (out of reach); the feet are on it.
            var pivot = new Vector3(1f, 2f, 1f);
            Assert.IsFalse(Probe().Probe(pivot).Hit);

            var withFeet = new PhysicsGroundProbe(~0, _player.transform, 0.3f, new MovementTuning().groundContactTolerance, () => new Vector3(0f, -2f, 0f));
            var result = withFeet.Probe(pivot);

            Assert.IsTrue(result.Hit);
            // Reported so that "pivot height - GroundY" is the feet's height above the ground.
            Assert.AreEqual(2f, result.GroundY, 0.02f);
        }

        [Test]
        public void The_players_own_colliders_are_not_ground()
        {
            var own = new GameObject("Hurtbox");
            own.transform.SetParent(_player.transform, false);
            own.transform.localPosition = new Vector3(0f, -0.3f, 0f);
            own.AddComponent<BoxCollider>().size = new Vector3(2f, 0.2f, 2f);
            _player.transform.position = new Vector3(0f, 6f, 0f);
            Physics.SyncTransforms();

            Assert.IsFalse(Probe().Probe(_player.transform.position).Hit);
        }
    }
}

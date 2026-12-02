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

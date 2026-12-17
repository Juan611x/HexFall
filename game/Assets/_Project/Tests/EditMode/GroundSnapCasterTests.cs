using HexFall.Player.Locomotion;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The snap cast on real colliders: the measured gap must be the real distance from the feet to the
    // ground, so the body is pulled down exactly onto it and the reach equals groundSnapDistance.
    public class GroundSnapCasterTests
    {
        private const float Height = 1.8f;
        private const float Radius = 0.3f;
        private const float Reach = 0.45f;

        private GameObject _floor;
        private readonly RaycastHit[] _hits = new RaycastHit[8];

        [SetUp]
        public void SetUp()
        {
            _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floor.transform.position = new Vector3(0f, -0.5f, 0f); // top face at y = 0
            _floor.transform.localScale = new Vector3(20f, 1f, 20f);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_floor);

        private GroundSnapProbe ProbeFeetAt(float feetHeight)
        {
            var center = new Vector3(0f, feetHeight + Height * 0.5f, 0f);
            return GroundSnapCaster.Probe(center, Height, Radius, Reach, ~0, null, _hits);
        }

        [TestCase(0.1f)]
        [TestCase(0.3f)]
        [TestCase(0.44f)]
        [TestCase(0.5f)]
        public void TheMeasuredGapIsTheFeetHeightAboveFlatGround(float feetHeight)
        {
            var probe = ProbeFeetAt(feetHeight);

            Assert.IsTrue(probe.Hit);
            Assert.AreEqual(feetHeight, probe.Distance, 0.005f);
            Assert.AreEqual(0f, probe.SlopeAngle, 0.1f);
        }

        [TestCase(0.1f, true)]
        [TestCase(0.3f, true)]
        [TestCase(0.44f, true)]
        [TestCase(0.5f, false)]
        public void TheBodySnapsOnlyWithinTheSnapDistance(float feetHeight, bool snaps)
        {
            var drop = GroundSnap.Distance(LocomotionStateId.Grounded, true, false, -2f, ProbeFeetAt(feetHeight), Reach, 45f);

            if (snaps) Assert.AreEqual(feetHeight, drop, 0.005f);
            else Assert.AreEqual(0f, drop);
        }

        [Test]
        public void NoGroundBelowFindsNothing()
        {
            _floor.SetActive(false);
            Physics.SyncTransforms();

            Assert.IsFalse(ProbeFeetAt(0.3f).Hit);
        }

        [Test]
        public void AColliderUnderTheBodysOwnRootIsNotGround()
        {
            var own = new GameObject("Body");
            _floor.transform.SetParent(own.transform, true);
            Physics.SyncTransforms();
            var center = new Vector3(0f, 0.3f + Height * 0.5f, 0f);

            var probe = GroundSnapCaster.Probe(center, Height, Radius, Reach, ~0, own.transform, _hits);

            Assert.IsFalse(probe.Hit);
            _floor.transform.SetParent(null, true);
            Object.DestroyImmediate(own);
        }

        [TestCase(true, false, true)]
        [TestCase(false, true, true)]
        [TestCase(true, true, true)]
        [TestCase(false, false, false)]
        public void TheSnapMoveCountsAsLandedOnlyWithContactBelow(bool contactBelow, bool controllerGrounded, bool landed)
        {
            Assert.AreEqual(landed, GroundSnap.Landed(contactBelow, controllerGrounded));
        }
    }
}

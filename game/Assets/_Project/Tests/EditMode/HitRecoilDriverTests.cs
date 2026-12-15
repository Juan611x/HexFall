using System.Collections.Generic;
using HexFall.Player;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // The body's reaction to a hit: HitFeedback kicks the recoil driver with the damage taken, and the driver turns
    // the springs into rotations of the rig's recoil handles (body axes). A dead wizard does not react.
    public class HitRecoilDriverTests
    {
        private const float Frame = 1f / 60f;
        private const float PivotHeight = 1f;

        private readonly List<Object> _made = new List<Object>();
        private GameObject _root;
        private HitFeedback _feedback;
        private HitRecoilDriver _driver;
        private Transform _spine, _chest, _head, _leftArm, _rightArm;
        private bool _dead;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Wizard");
            _made.Add(_root);
            var pivot = Handle("Pivot");
            pivot.localPosition = Vector3.up * PivotHeight;
            _spine = Handle("SpineRecoil");
            _chest = Handle("ChestRecoil");
            _head = Handle("HeadRecoil");
            _leftArm = Handle("LeftArmRecoil");
            _rightArm = Handle("RightArmRecoil");

            _feedback = _root.AddComponent<HitFeedback>();
            _driver = _root.AddComponent<HitRecoilDriver>();
            _driver.SetRig(pivot, _spine, _chest, _head, _leftArm, _rightArm);
            _driver.DeadQuery = () => _dead;
            _dead = false;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private Transform Handle(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(_root.transform, false);
            return t;
        }

        // A bolt from straight ahead striking the body at the given local point (above the pivot for the chest).
        private static HitInfo FrontHit(Vector3 point) => new HitInfo(15, null, point, Vector3.forward);

        private void Run(int frames)
        {
            for (var i = 0; i < frames; i++) _driver.Tick(Frame);
        }

        private static float SignedAngle(float degrees) => Mathf.DeltaAngle(0f, degrees);

        // The arm's swing about its configured axis (the rig binds in T-pose, so a hanging arm swings back about
        // +y for the right arm and -y for the left one); + swings the hand back.
        private static float Swing(Transform arm, Vector3 axis)
        {
            arm.localRotation.ToAngleAxis(out var angle, out var turnAxis);
            if (angle < 1e-4f) return 0f;
            return Mathf.DeltaAngle(0f, angle) * Vector3.Dot(turnAxis, axis);
        }

        private float RightSwing => Swing(_rightArm, Vector3.up);

        private float LeftSwing => Swing(_leftArm, Vector3.down);

        [Test]
        public void A_hit_that_took_damage_kicks_the_recoil()
        {
            _feedback.Show(FrontHit(new Vector3(0f, 1.5f, 0.2f)), 15);
            Run(3);

            Assert.AreNotEqual(Vector3.zero, _driver.BodyAngles);
            Assert.AreNotEqual(Quaternion.identity, _chest.localRotation);
        }

        [Test]
        public void A_fully_absorbed_hit_does_not_move_the_body()
        {
            _feedback.Show(FrontHit(new Vector3(0f, 1.5f, 0.2f)), 0);
            Run(3);

            Assert.AreEqual(Vector3.zero, _driver.BodyAngles);
            Assert.AreEqual(Quaternion.identity, _chest.localRotation);
        }

        [Test]
        public void A_centre_chest_hit_from_the_front_leans_the_torso_back_without_a_twist()
        {
            _feedback.Show(FrontHit(new Vector3(0f, 1.5f, 0.2f)), 15);
            Run(5);

            var chest = _chest.localEulerAngles;
            Assert.Less(SignedAngle(chest.x), -0.5f, "the top tips backward");
            Assert.AreEqual(0f, SignedAngle(chest.y), 0.01f, "no twist");
            Assert.AreEqual(0f, SignedAngle(chest.z), 0.01f, "no roll");
            Assert.Less(SignedAngle(_spine.localEulerAngles.x), 0f, "the spine bends back too");
        }

        [Test]
        public void A_right_shoulder_hit_from_the_front_turns_the_right_shoulder_back_and_swings_that_arm_back()
        {
            _feedback.Show(FrontHit(new Vector3(0.25f, 1.5f, 0.2f)), 15);
            Run(5);

            Assert.Greater(SignedAngle(_chest.localEulerAngles.y), 0.5f, "right shoulder back");
            Assert.Greater(RightSwing, 0f, "struck arm swings back");
            Assert.Less(LeftSwing, 0f, "the other arm opens forward");
            Assert.Greater(Mathf.Abs(RightSwing), Mathf.Abs(LeftSwing));
        }

        [Test]
        public void A_left_shoulder_hit_mirrors_the_right_one()
        {
            _feedback.Show(FrontHit(new Vector3(-0.25f, 1.5f, 0.2f)), 15);
            Run(5);

            Assert.Less(SignedAngle(_chest.localEulerAngles.y), -0.5f, "left shoulder back");
            Assert.Greater(LeftSwing, 0f, "struck arm swings back");
            Assert.Less(RightSwing, 0f);
        }

        [Test]
        public void The_hit_is_read_in_the_wizards_own_axes()
        {
            _root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            var worldPoint = _root.transform.TransformPoint(new Vector3(0.25f, 1.5f, 0.2f));
            var worldNormal = _root.transform.TransformDirection(Vector3.forward);

            _feedback.Show(new HitInfo(15, null, worldPoint, worldNormal), 15);
            Run(5);

            Assert.Greater(SignedAngle(_chest.localEulerAngles.y), 0.5f, "same reaction as an unturned wizard");
        }

        [Test]
        public void The_exaggeration_scales_every_handle_rotation()
        {
            _driver.Exaggeration = 1f;
            _feedback.Show(FrontHit(new Vector3(0.25f, 1.5f, 0.2f)), 15);
            Run(5);
            var chestYaw = SignedAngle(_chest.localEulerAngles.y);
            var headPitch = SignedAngle(_head.localEulerAngles.x);
            var armSwing = RightSwing;

            _driver.Exaggeration = 2f;
            _driver.Tick(0f);

            Assert.AreEqual(chestYaw * 2f, SignedAngle(_chest.localEulerAngles.y), 0.01f);
            Assert.AreEqual(headPitch * 2f, SignedAngle(_head.localEulerAngles.x), 0.01f);
            Assert.AreEqual(armSwing * 2f, RightSwing, 0.01f);
        }

        [Test]
        public void The_head_moves_with_the_hit_too()
        {
            _feedback.Show(FrontHit(new Vector3(0f, 1.5f, 0.2f)), 15);
            Run(5);

            Assert.Less(SignedAngle(_head.localEulerAngles.x), 0f);
        }

        [Test]
        public void The_handles_return_to_rest_once_the_recoil_settles()
        {
            _feedback.Show(FrontHit(new Vector3(0.25f, 1.5f, 0.2f)), 15);
            Run(600);

            Assert.IsTrue(_driver.AtRest);
            foreach (var handle in new[] { _spine, _chest, _head, _leftArm, _rightArm })
                Assert.AreEqual(Quaternion.identity, handle.localRotation, handle.name);
        }

        [Test]
        public void A_dead_wizard_ignores_hits()
        {
            _dead = true;
            _feedback.Show(FrontHit(new Vector3(0f, 1.5f, 0.2f)), 15);
            Run(3);

            Assert.IsTrue(_driver.AtRest);
            Assert.AreEqual(Quaternion.identity, _chest.localRotation);
        }

        [Test]
        public void Dying_mid_recoil_drops_it_at_once()
        {
            _feedback.Show(FrontHit(new Vector3(0.25f, 1.5f, 0.2f)), 15);
            Run(3);
            _dead = true;
            Run(1);

            Assert.IsTrue(_driver.AtRest);
            Assert.AreEqual(Quaternion.identity, _chest.localRotation);
            Assert.AreEqual(Quaternion.identity, _head.localRotation);
        }

        [Test]
        public void A_driver_with_no_handles_still_takes_hits()
        {
            _driver.SetRig(null, null, null, null, null, null);

            Assert.DoesNotThrow(() =>
            {
                _feedback.Show(FrontHit(new Vector3(0f, 1.5f, 0.2f)), 15);
                Run(3);
            });
        }
    }
}

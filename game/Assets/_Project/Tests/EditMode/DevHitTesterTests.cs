using System.Collections.Generic;
using HexFall.Player;
using HexFall.UI;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // The development hit tester: fakes a hit on a chosen spot of the wizard's body through HitFeedback, so the recoil
    // (and the hit shell and damage number) can be tried on any spot without a shooter lined up.
    public class DevHitTesterTests
    {
        private const float Frame = 1f / 60f;

        private readonly List<Object> _made = new List<Object>();
        private readonly List<int> _numbers = new List<int>();
        private GameObject _root;
        private HitRecoilDriver _driver;
        private DevHitTester _tester;

        private void Collect(Vector3 at, int amount) => _numbers.Add(amount);

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Wizard");
            _made.Add(_root);
            var pivot = Child("Pivot", new Vector3(0f, 0.75f, 0f));
            var chest = Child("Chest", new Vector3(0f, 1.0f, 0f));
            var head = Child("Head", new Vector3(0f, 1.3f, 0f));
            var leftShoulder = Child("ShoulderL", new Vector3(-0.2f, 1.12f, 0f));
            var rightShoulder = Child("ShoulderR", new Vector3(0.2f, 1.12f, 0f));

            _root.AddComponent<HitFeedback>();
            _driver = _root.AddComponent<HitRecoilDriver>();
            _driver.SetRig(pivot, Child("S", Vector3.zero), Child("C", Vector3.zero), Child("H", Vector3.zero),
                Child("AL", Vector3.zero), Child("AR", Vector3.zero));
            _driver.DeadQuery = () => false;
            _tester = _root.AddComponent<DevHitTester>();
            _tester.SetAnchors(chest, head, leftShoulder, rightShoulder);
            DamageFeed.Dealt += Collect;
        }

        [TearDown]
        public void TearDown()
        {
            DamageFeed.Dealt -= Collect;
            _numbers.Clear();
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private Transform Child(string name, Vector3 localPosition)
        {
            var t = new GameObject(name).transform;
            t.SetParent(_root.transform, false);
            t.localPosition = localPosition;
            return t;
        }

        private Vector3 StrikeAndSettle(DevHitSpot spot)
        {
            Assert.IsTrue(_tester.Strike(spot));
            for (var i = 0; i < 5; i++) _driver.Tick(Frame);
            return _driver.BodyAngles;
        }

        [Test]
        public void A_chest_hit_from_the_front_leans_the_body_back()
        {
            var angles = StrikeAndSettle(DevHitSpot.ChestFront);

            Assert.Less(angles.x, -0.5f);
            Assert.AreEqual(0f, angles.y, 0.01f);
        }

        [Test]
        public void A_hit_in_the_back_tips_the_body_forward()
        {
            var angles = StrikeAndSettle(DevHitSpot.ChestBack);

            Assert.Greater(angles.x, 0.5f);
            Assert.AreEqual(0f, angles.y, 0.01f);
        }

        [Test]
        public void A_right_shoulder_hit_turns_the_right_shoulder_back()
        {
            Assert.Greater(StrikeAndSettle(DevHitSpot.RightShoulder).y, 0.5f);
        }

        [Test]
        public void A_left_shoulder_hit_turns_the_left_shoulder_back()
        {
            Assert.Less(StrikeAndSettle(DevHitSpot.LeftShoulder).y, -0.5f);
        }

        [Test]
        public void A_head_hit_snaps_the_head_back()
        {
            StrikeAndSettle(DevHitSpot.Head);

            Assert.Less(_driver.HeadAngles.x, -0.5f);
        }

        [Test]
        public void A_strike_reads_the_spots_in_the_wizards_own_axes()
        {
            _root.transform.rotation = Quaternion.Euler(0f, -120f, 0f);

            Assert.Greater(StrikeAndSettle(DevHitSpot.RightShoulder).y, 0.5f);
        }

        [Test]
        public void A_strike_shows_the_damage_number_too()
        {
            _tester.Strike(DevHitSpot.ChestFront);

            Assert.AreEqual(1, _numbers.Count);
            Assert.Greater(_numbers[0], 0);
        }

        [Test]
        public void A_copy_showing_the_servers_state_is_not_struck()
        {
            _root.AddComponent<PlayerVitals>().UseReplicatedState(true);

            Assert.IsFalse(_tester.Strike(DevHitSpot.ChestFront));
            Assert.IsEmpty(_numbers);
            Assert.IsTrue(_driver.AtRest);
        }

        [Test]
        public void A_spot_with_no_anchor_strikes_nothing()
        {
            _tester.SetAnchors(null, null, null, null);

            Assert.IsFalse(_tester.Strike(DevHitSpot.ChestFront));
            Assert.IsEmpty(_numbers);
        }
    }
}

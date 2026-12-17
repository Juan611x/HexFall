using System.Collections.Generic;
using System.Reflection;
using HexFall.Tutorial.Runtime;
using HexFall.World;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // Groups are scene objects shown or hidden by id; several objects may share an id.
    public class TutorialGroupSetTests
    {
        private GameObject _root;

        [SetUp]
        public void SetUp() => _root = new GameObject("Root");

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        private TutorialGroup Group(string id, bool active = true)
        {
            var go = new GameObject("g_" + id);
            go.transform.SetParent(_root.transform);
            var group = go.AddComponent<TutorialGroup>();
            typeof(TutorialGroup).GetField("groupId", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(group, id);
            go.SetActive(active);
            return group;
        }

        [Test]
        public void AGroupExposesItsId() => Assert.AreEqual("orbs", Group("orbs").GroupId);

        [Test]
        public void SetShownActivatesAndDeactivatesTheObject()
        {
            var group = Group("orbs");
            group.SetShown(false);
            Assert.IsFalse(group.gameObject.activeSelf);
            group.SetShown(true);
            Assert.IsTrue(group.gameObject.activeSelf);
        }

        [Test]
        public void ShowingAnIdActsOnEveryGroupThatSharesIt()
        {
            var a1 = Group("dummies", false);
            var a2 = Group("dummies", false);
            var other = Group("orbs", false);
            var set = new TutorialGroupSet(new[] { a1, a2, other });
            set.SetShown("dummies", true);
            Assert.IsTrue(a1.gameObject.activeSelf);
            Assert.IsTrue(a2.gameObject.activeSelf);
            Assert.IsFalse(other.gameObject.activeSelf);
        }

        [Test]
        public void HideAllHidesEveryGroup()
        {
            var a = Group("a");
            var b = Group("b");
            var set = new TutorialGroupSet(new[] { a, b });
            set.HideAll();
            Assert.IsFalse(a.gameObject.activeSelf);
            Assert.IsFalse(b.gameObject.activeSelf);
        }

        [Test]
        public void AnUnknownIdIsReportedByTheReturnValue()
        {
            var set = new TutorialGroupSet(new[] { Group("a") });
            Assert.IsFalse(set.SetShown("nope", true));
            Assert.IsTrue(set.SetShown("a", true));
        }

        private static void SetAppearClip(TutorialGroup group, AudioClip clip) =>
            typeof(TutorialGroup).GetField("appearClip", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(group, clip);

        private static List<(AudioClip clip, Vector3 position)> RecordSfx(out System.Action<AudioClip, Vector3, float> handler)
        {
            var played = new List<(AudioClip, Vector3)>();
            handler = (clip, position, _) => played.Add((clip, position));
            SpatialSfx.Requested += handler;
            return played;
        }

        [Test]
        public void ShowingAHiddenGroupPlaysItsAppearSoundWhereItStands()
        {
            var group = Group("dummies", false);
            group.transform.position = new Vector3(1f, 2f, 3f);
            var clip = AudioClip.Create("appear", 100, 1, 44100, false);
            SetAppearClip(group, clip);
            var played = RecordSfx(out var handler);
            try
            {
                group.SetShown(true);
                Assert.AreEqual(1, played.Count);
                Assert.AreSame(clip, played[0].clip);
                Assert.AreEqual(new Vector3(1f, 2f, 3f), played[0].position);
            }
            finally
            {
                SpatialSfx.Requested -= handler;
                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void HidingOrReshowingAVisibleGroupIsSilent()
        {
            var group = Group("dummies");
            var clip = AudioClip.Create("appear", 100, 1, 44100, false);
            SetAppearClip(group, clip);
            var played = RecordSfx(out var handler);
            try
            {
                group.SetShown(true);
                group.SetShown(false);
                Assert.AreEqual(0, played.Count);
            }
            finally
            {
                SpatialSfx.Requested -= handler;
                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void NullAndDestroyedGroupsAreSkipped()
        {
            var gone = Group("gone");
            var live = Group("live");
            var set = new TutorialGroupSet(new[] { gone, null, live });
            Object.DestroyImmediate(gone.gameObject);
            Assert.DoesNotThrow(() => set.HideAll());
            Assert.IsFalse(live.gameObject.activeSelf);
        }
    }
}

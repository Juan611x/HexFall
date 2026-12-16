using System.Reflection;
using HexFall.Tutorial.Runtime;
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

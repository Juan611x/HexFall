using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // The rock bolt's body: a random mesh and orientation per launch, then a tumble around a random axis.
    public class TumblingVariantTests
    {
        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private T Track<T>(T o) where T : Object
        {
            _made.Add(o);
            return o;
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(target, value);

        private Mesh NewMesh(string name) => Track(new Mesh { name = name });

        private (TumblingVariant tumbling, MeshFilter filter) NewBody(params Mesh[] variants)
        {
            var go = Track(new GameObject("Body"));
            var filter = go.AddComponent<MeshFilter>();
            var tumbling = go.AddComponent<TumblingVariant>();
            Set(tumbling, "variants", variants);
            return (tumbling, filter);
        }

        [Test]
        public void PickSetsTheChosenMeshAndRotation()
        {
            var a = NewMesh("A");
            var b = NewMesh("B");
            var (tumbling, filter) = NewBody(a, b);
            var rotation = Quaternion.Euler(10f, 20f, 30f);

            tumbling.Pick(1, rotation, Vector3.up, 90f);

            Assert.AreSame(b, filter.sharedMesh);
            Assert.AreEqual(0f, Quaternion.Angle(rotation, tumbling.transform.localRotation), 0.01f);
        }

        [Test]
        public void SpinRotatesBySpeedTimesDeltaAroundTheAxis()
        {
            var (tumbling, _) = NewBody(NewMesh("A"));
            tumbling.Pick(0, Quaternion.identity, Vector3.up, 90f);

            tumbling.Spin(0.5f);

            var expected = Quaternion.AngleAxis(45f, Vector3.up);
            Assert.AreEqual(0f, Quaternion.Angle(expected, tumbling.transform.localRotation), 0.01f);
        }

        [Test]
        public void AnEmptyVariantsArrayLeavesTheMeshAlone()
        {
            var original = NewMesh("Original");
            var (tumbling, filter) = NewBody();
            filter.sharedMesh = original;

            Assert.DoesNotThrow(() => tumbling.Pick(0, Quaternion.identity, Vector3.up, 90f));
            Assert.DoesNotThrow(tumbling.Randomize);

            Assert.AreSame(original, filter.sharedMesh);
        }

        [Test]
        public void NullVariantsLeaveTheMeshAlone()
        {
            var original = NewMesh("Original");
            var (tumbling, filter) = NewBody();
            Set(tumbling, "variants", null);
            filter.sharedMesh = original;

            Assert.DoesNotThrow(() => tumbling.Pick(0, Quaternion.identity, Vector3.up, 90f));
            Assert.DoesNotThrow(tumbling.Randomize);

            Assert.AreSame(original, filter.sharedMesh);
        }

        [Test]
        public void AnOutOfRangeIndexIsClampedIntoTheArray()
        {
            var a = NewMesh("A");
            var b = NewMesh("B");
            var (tumbling, filter) = NewBody(a, b);

            tumbling.Pick(99, Quaternion.identity, Vector3.up, 0f);
            Assert.AreSame(b, filter.sharedMesh);

            tumbling.Pick(-3, Quaternion.identity, Vector3.up, 0f);
            Assert.AreSame(a, filter.sharedMesh);
        }

        // OnEnable and Update only fire on their own in play mode, so the hooks are invoked as Unity would.
        private static void Invoke(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, null);

        [Test]
        public void OnEnableRerollsTheMeshAndOrientationForAPooledRelaunch()
        {
            var variants = new[] { NewMesh("A"), NewMesh("B"), NewMesh("C") };
            var (tumbling, filter) = NewBody(variants);
            var sentinel = NewMesh("Sentinel");
            filter.sharedMesh = sentinel;
            tumbling.transform.localRotation = Quaternion.identity;

            Invoke(tumbling, "OnEnable");

            Assert.Contains(filter.sharedMesh, variants, "a variant was picked");
            Assert.AreNotSame(sentinel, filter.sharedMesh, "the old mesh was replaced");
            Assert.Greater(Quaternion.Angle(Quaternion.identity, tumbling.transform.localRotation), 0f, "a random orientation was rolled");
        }

        [Test]
        public void UpdateDrivesTheSpinWithTheFrameTime()
        {
            var (tumbling, _) = NewBody(NewMesh("A"));
            tumbling.Pick(0, Quaternion.identity, Vector3.up, 90f);
            if (Time.deltaTime <= 0f)
                Assert.Ignore("Time.deltaTime is 0 in EditMode, so Update cannot be observed spinning; Spin(dt) is covered by SpinRotatesBySpeedTimesDeltaAroundTheAxis.");

            Invoke(tumbling, "Update");

            var expected = Quaternion.AngleAxis(90f * Time.deltaTime, Vector3.up);
            Assert.Greater(Quaternion.Angle(Quaternion.identity, tumbling.transform.localRotation), 0f, "Update spun the body");
            Assert.AreEqual(0f, Quaternion.Angle(expected, tumbling.transform.localRotation), 0.01f);
        }

        [Test]
        public void RandomizeOnlyEverPicksMeshesFromTheArray()
        {
            var meshes = new[] { NewMesh("A"), NewMesh("B"), NewMesh("C") };
            var (tumbling, filter) = NewBody(meshes);

            for (var i = 0; i < 30; i++)
            {
                tumbling.Randomize();
                Assert.Contains(filter.sharedMesh, meshes);
            }
        }
    }
}

using System.Reflection;
using HexFall.Player;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    public class ShieldFitTests
    {
        private const float StandH = 1.8f, StandC = 0.93f, Y = 0.95f, S = 2.1f;

        [Test]
        public void Standing_returns_exactly_the_authored_values()
        {
            var (y, s) = ShieldFit.For(StandC, StandH, StandC, StandH, Y, S);
            Assert.AreEqual(Y, y);
            Assert.AreEqual(S, s);
        }

        [Test]
        public void Crouched_lowers_the_shield_to_the_body_center_and_shrinks_it()
        {
            var (y, s) = ShieldFit.For(0.58f, 1.1f, StandC, StandH, Y, S);
            Assert.AreEqual(Y - 0.35f, y, 1e-5f);
            Assert.Less(s, S);
            Assert.AreEqual(S * 1.1f / 1.8f, s, 1e-5f);
        }

        [Test]
        public void Scale_is_floored_and_never_grows_past_standing()
        {
            Assert.AreEqual(S * ShieldFit.MinRatio, ShieldFit.For(0.2f, 0.2f, StandC, StandH, Y, S).scale, 1e-5f);
            Assert.AreEqual(S, ShieldFit.For(StandC, 3f, StandC, StandH, Y, S).scale, 1e-5f);
        }

        [TestCase(float.NaN, 1.1f, 1.8f)]
        [TestCase(0.58f, float.PositiveInfinity, 1.8f)]
        [TestCase(0.58f, 1.1f, 0f)]
        [TestCase(0.58f, -1f, 1.8f)]
        public void Invalid_inputs_fall_back_to_the_authored_values(float centerY, float height, float standHeight)
        {
            var (y, s) = ShieldFit.For(centerY, height, StandC, standHeight, Y, S);
            Assert.AreEqual(Y, y);
            Assert.AreEqual(S, s);
        }

        [Test]
        public void MagicShield_follows_the_controller_capsule()
        {
            var (body, go, shield, controller) = NewBodyWithShield(true);
            try
            {
                controller.height = 1.1f;
                controller.center = new Vector3(0f, 0.58f, 0f);
                shield.FollowBody();
                Assert.AreEqual(Y - 0.35f, go.transform.localPosition.y, 1e-5f);
                Assert.AreEqual(S * 1.1f / 1.8f, go.transform.localScale.x, 1e-5f);
                Assert.AreEqual(go.transform.localScale.x, go.transform.localScale.z, 1e-6f);

                controller.height = 1.8f;
                controller.center = new Vector3(0f, StandC, 0f);
                shield.FollowBody();
                Assert.AreEqual(Y, go.transform.localPosition.y, 1e-5f);
                Assert.AreEqual(S, go.transform.localScale.x, 1e-5f);
            }
            finally { Object.DestroyImmediate(body); }
        }

        [Test]
        public void MagicShield_without_a_controller_keeps_its_authored_transform()
        {
            var (body, go, shield, _) = NewBodyWithShield(false);
            try
            {
                shield.FollowBody();
                Assert.AreEqual(Y, go.transform.localPosition.y);
                Assert.AreEqual(S, go.transform.localScale.x);
            }
            finally { Object.DestroyImmediate(body); }
        }

        private static (GameObject body, GameObject go, MagicShield shield, CharacterController controller) NewBodyWithShield(bool withController)
        {
            var body = new GameObject("Body");
            CharacterController controller = null;
            if (withController)
            {
                controller = body.AddComponent<CharacterController>();
                controller.height = StandH;
                controller.center = new Vector3(0f, StandC, 0f);
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.transform.SetParent(body.transform, false);
            go.transform.localPosition = new Vector3(0f, Y, 0f);
            go.transform.localScale = Vector3.one * S;
            go.GetComponent<Renderer>().sharedMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/_Project/VFX/WindShield/Materials/M_WindShield.mat");
            var shield = go.AddComponent<MagicShield>();
            typeof(MagicShield).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(shield, null);
            return (body, go, shield, controller);
        }
    }
}

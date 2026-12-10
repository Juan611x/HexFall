using HexFall.Net;
using HexFall.Player.Locomotion;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The component that drives the cut line on the wizard's body renderers through property blocks.
    public class RiseDissolveBodyTests
    {
        private static readonly int CutId = Shader.PropertyToID("_DissolveY");
        private static readonly int SuitColorId = Shader.PropertyToID("_SuitColor");

        private GameObject _root;
        private Material _psx;
        private Material _plain;

        [SetUp]
        public void SetUp()
        {
            _psx = new Material(Shader.Find("HexFall/PSX Lit"));
            _plain = new Material(Shader.Find("Hidden/InternalErrorShader"));
            _root = new GameObject("Wizard");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_psx);
            Object.DestroyImmediate(_plain);
        }

        private MeshRenderer AddBody(string name, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(_root.transform, false);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        private static float BlockCut(Renderer renderer)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block, 0);
            return block.GetFloat(CutId);
        }

        private static void AssertColor(Color expected, Color actual, string message)
        {
            Assert.AreEqual(expected.r, actual.r, 1e-4f, message + " (red)");
            Assert.AreEqual(expected.g, actual.g, 1e-4f, message + " (green)");
            Assert.AreEqual(expected.b, actual.b, 1e-4f, message + " (blue)");
        }

        [Test]
        public void While_rising_every_body_renderer_gets_the_cut_at_the_feet_plus_the_curve()
        {
            _root.transform.position = new Vector3(3f, 2f, 1f);
            var a = AddBody("A", _psx);
            var b = AddBody("B", _psx);
            var body = _root.AddComponent<RiseDissolveBody>();

            body.Step(true, 0f);

            Assert.AreEqual(2f + RiseDissolve.CutHeight(0f), BlockCut(a), 1e-4f);
            Assert.AreEqual(2f + RiseDissolve.CutHeight(0f), BlockCut(b), 1e-4f);
        }

        [Test]
        public void The_cut_climbs_with_time()
        {
            var a = AddBody("A", _psx);
            var body = _root.AddComponent<RiseDissolveBody>();
            body.Step(true, 0f);
            var before = BlockCut(a);

            body.Step(true, 0.5f);

            Assert.Greater(BlockCut(a), before);
        }

        [Test]
        public void The_cut_follows_the_wizard_standing_on_a_new_height()
        {
            var a = AddBody("A", _psx);
            var body = _root.AddComponent<RiseDissolveBody>();
            body.Step(true, 0f);
            _root.transform.position = new Vector3(0f, 5f, 0f);

            body.Step(true, 0f);

            Assert.AreEqual(5f + RiseDissolve.CutHeight(0f), BlockCut(a), 1e-4f);
        }

        [Test]
        public void When_the_rise_ends_the_body_is_fully_visible_again()
        {
            var a = AddBody("A", _psx);
            var body = _root.AddComponent<RiseDissolveBody>();
            body.Step(true, 0.2f);

            body.Step(false, 0.1f);

            Assert.AreEqual(RiseDissolve.Visible, BlockCut(a));
        }

        [Test]
        public void When_the_rise_runs_out_the_body_is_fully_visible_again()
        {
            var a = AddBody("A", _psx);
            var body = _root.AddComponent<RiseDissolveBody>();

            body.Step(true, 0f);
            body.Step(true, 60f);

            Assert.Greater(BlockCut(a), 1000f);
        }

        [Test]
        public void A_wizard_that_never_rose_gets_no_property_block()
        {
            var a = AddBody("A", _psx);
            var body = _root.AddComponent<RiseDissolveBody>();

            body.Step(false, 0.1f);

            Assert.IsFalse(a.HasPropertyBlock());
        }

        [Test]
        public void The_suit_tint_in_the_property_block_survives_the_dissolve()
        {
            var a = AddBody("A", _psx);
            var tint = new Color(0.8f, 0.1f, 0.3f, 1f);
            var suit = new MaterialPropertyBlock();
            suit.SetColor(SuitColorId, tint);
            a.SetPropertyBlock(suit, 0);
            var body = _root.AddComponent<RiseDissolveBody>();

            body.Step(true, 0.2f);
            var during = new MaterialPropertyBlock();
            a.GetPropertyBlock(during, 0);
            body.Step(false, 0f);
            var after = new MaterialPropertyBlock();
            a.GetPropertyBlock(after, 0);

            AssertColor(tint, during.GetColor(SuitColorId), "while rising");
            AssertColor(tint, after.GetColor(SuitColorId), "after the rise");
        }

        [Test]
        public void Renderers_without_the_dissolve_property_are_left_alone()
        {
            var other = AddBody("Other", _plain);
            var body = _root.AddComponent<RiseDissolveBody>();

            body.Step(true, 0.2f);

            Assert.IsFalse(other.HasPropertyBlock());
        }

        [Test]
        public void Renderers_added_after_the_first_step_are_picked_up_on_the_next_rise()
        {
            var body = _root.AddComponent<RiseDissolveBody>();
            body.Step(true, 0f);
            body.Step(false, 0f);
            var late = AddBody("Late", _psx);

            body.Step(true, 0f);

            Assert.AreEqual(RiseDissolve.CutHeight(0f), BlockCut(late), 1e-4f);
        }

        [Test]
        public void A_second_rise_starts_again_from_the_bottom()
        {
            var a = AddBody("A", _psx);
            var body = _root.AddComponent<RiseDissolveBody>();
            body.Step(true, 0f);
            body.Step(true, 0.7f);
            body.Step(false, 0f);

            body.Step(true, 0f);

            Assert.AreEqual(RiseDissolve.CutHeight(0f), BlockCut(a), 1e-4f);
        }

        [Test]
        public void Restoring_mid_rise_restores_the_body()
        {
            var a = AddBody("A", _psx);
            var body = _root.AddComponent<RiseDissolveBody>();
            body.Step(true, 0.2f);

            body.Restore();

            Assert.AreEqual(RiseDissolve.Visible, BlockCut(a));
        }
    }
}

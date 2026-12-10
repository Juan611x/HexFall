using System.IO;
using System.Text.RegularExpressions;
using HexFall.Player.Locomotion;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // PSXLit hides everything above a world-height cut line (the wizard materializing from the respawn circle)
    // and glows white on the line. The default cut is far above any body, so ordinary rendering is unchanged.
    public class PsxLitDissolveShaderTests
    {
        private const string ShaderPath = "Assets/_Project/Rendering/Shaders/PSXLit.shader";

        private static string Source() => File.ReadAllText(ShaderPath);

        private static string Pass(string name)
        {
            var source = Source();
            var start = source.IndexOf("Name \"" + name + "\"", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, "pass " + name + " not found");
            var next = source.IndexOf("Pass\n", start, System.StringComparison.Ordinal);
            return next < 0 ? source.Substring(start) : source.Substring(start, next - start);
        }

        private static Material NewMaterial() => new Material(Shader.Find("HexFall/PSX Lit"));

        [Test]
        public void The_default_cut_is_far_above_any_body()
        {
            var material = NewMaterial();
            try
            {
                Assert.IsTrue(material.HasProperty("_DissolveY"), "_DissolveY property");
                Assert.AreEqual(RiseDissolve.Visible, material.GetFloat("_DissolveY"));
            }
            finally { Object.DestroyImmediate(material); }
        }

        [Test]
        public void The_default_edge_is_white_and_as_wide_as_the_model_assumes()
        {
            var material = NewMaterial();
            try
            {
                Assert.AreEqual(RiseDissolve.EdgeWidth, material.GetFloat("_DissolveEdge"), 1e-5f);
                var color = material.GetColor("_DissolveColor");
                Assert.AreEqual(1f, color.r, 1e-5f);
                Assert.AreEqual(1f, color.g, 1e-5f);
                Assert.AreEqual(1f, color.b, 1e-5f);
            }
            finally { Object.DestroyImmediate(material); }
        }

        [Test]
        public void The_dissolve_values_live_in_the_per_material_buffer_for_the_srp_batcher()
        {
            var buffer = Regex.Match(Source(), @"CBUFFER_START\(UnityPerMaterial\)(.*?)CBUFFER_END", RegexOptions.Singleline);
            Assert.IsTrue(buffer.Success);
            StringAssert.Contains("_DissolveY", buffer.Value);
            StringAssert.Contains("_DissolveEdge", buffer.Value);
            StringAssert.Contains("_DissolveColor", buffer.Value);
        }

        [TestCase("ForwardLit")]
        [TestCase("ShadowCaster")]
        [TestCase("DepthOnly")]
        public void Every_pass_clips_above_the_cut_so_the_hidden_part_casts_no_shadow(string pass)
        {
            StringAssert.IsMatch(@"clip\(\s*_DissolveY\s*-\s*[A-Za-z_.]*(positionWS\.y|positionY)\s*\)", Pass(pass));
        }

        [Test]
        public void The_forward_pass_glows_on_the_cut_line()
        {
            StringAssert.Contains("_DissolveColor", Pass("ForwardLit"));
            StringAssert.Contains("_DissolveEdge", Pass("ForwardLit"));
        }
    }
}

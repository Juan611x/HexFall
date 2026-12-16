using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // PSXLit can cut out texels below an alpha threshold (foliage cards, double sided through _Cull).
    // The toggle is off by default, so every existing material renders exactly as before.
    public class PsxLitAlphaClipShaderTests
    {
        private const string ShaderPath = "Assets/_Project/Rendering/Shaders/PSXLit.shader";

        private static string Pass(string name)
        {
            var source = File.ReadAllText(ShaderPath);
            var start = source.IndexOf("Name \"" + name + "\"", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, "pass " + name + " not found");
            var next = source.IndexOf("Pass\n", start, System.StringComparison.Ordinal);
            return next < 0 ? source.Substring(start) : source.Substring(start, next - start);
        }

        [Test]
        public void Alpha_clip_is_off_by_default_with_a_half_cutoff()
        {
            var material = new Material(Shader.Find("HexFall/PSX Lit"));
            try
            {
                Assert.IsTrue(material.HasProperty("_AlphaClip"), "_AlphaClip property");
                Assert.IsTrue(material.HasProperty("_Cutoff"), "_Cutoff property");
                Assert.AreEqual(0f, material.GetFloat("_AlphaClip"));
                Assert.AreEqual(0.5f, material.GetFloat("_Cutoff"), 1e-5f);
                Assert.IsFalse(material.IsKeywordEnabled("_ALPHATEST_ON"), "keyword off by default");
            }
            finally { Object.DestroyImmediate(material); }
        }

        [TestCase("ForwardLit")]
        [TestCase("ShadowCaster")]
        [TestCase("DepthOnly")]
        public void Every_pass_clips_below_the_cutoff_when_the_toggle_is_on(string pass)
        {
            var source = Pass(pass);
            StringAssert.Contains("_ALPHATEST_ON", source);
            StringAssert.Contains("_Cutoff", source);
        }
    }
}

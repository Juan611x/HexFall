using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using HexFall.Player;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // PSXLit mirrors SuitTint.Recolor in HLSL. The C# side is tested; these tests tie the shader source to it so the
    // two cannot drift apart silently.
    public class SuitShaderMirrorTests
    {
        private const string ShaderPath = "Assets/_Project/Rendering/Shaders/PSXLit.shader";

        private static string Source() => File.ReadAllText(ShaderPath);

        [Test]
        public void TheShaderReferenceLuminanceEqualsSuitTint()
        {
            var match = Regex.Match(Source(), @"#define\s+SUIT_REFERENCE_LUMINANCE\s+([0-9]*\.?[0-9]+)");
            Assert.IsTrue(match.Success, "SUIT_REFERENCE_LUMINANCE is not defined in PSXLit.shader");
            var value = float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.AreEqual(SuitTint.ReferenceLuminance, value, 1e-6f);
        }

        [Test]
        public void TheShaderScalesByTheLuminanceRatio()
        {
            StringAssert.IsMatch(@"_SuitColor\.rgb\s*\*\s*\(\s*luminance\s*/\s*SUIT_REFERENCE_LUMINANCE\s*\)", Source());
        }

        [Test]
        public void TheShaderNormalisesByTheLargestChannel()
        {
            // recolor /= max(1, max(r, max(g, b))): only overshooting results are scaled, as in SuitTint.Recolor.
            StringAssert.IsMatch(
                @"recolor\s*/=\s*max\(\s*1\.0h?\s*,\s*max\(\s*recolor\.r\s*,\s*max\(\s*recolor\.g\s*,\s*recolor\.b\s*\)\s*\)\s*\)",
                Source());
        }
    }
}

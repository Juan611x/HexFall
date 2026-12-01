using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The water bands of the water orb: the same curved strips and FlameBands adapter as the fire orb (FlameBandMesh,
    // FlameCardScheduler), with the HexFall/WaterBand shader: streams flowing horizontally around the orb along U (not
    // rising), foam streaks, soft side/top/bottom fades, alpha blended, PSX snap from the wind shield's shared include.
    public class WaterBandTests
    {
        private const string ShaderPath = "Assets/_Project/VFX/WaterOrb/Shaders/WaterBand.shader";
        private const string MaterialPath = "Assets/_Project/VFX/WaterOrb/Materials/M_WaterBand.mat";
        private const string OrbMaterialPath = "Assets/_Project/VFX/WaterOrb/Materials/M_WaterOrb.mat";
        private const string SharedPath = "Assets/_Project/VFX/WindShield/Shaders/WindShieldShared.hlsl";

        [Test]
        public void Shader_compiles_without_errors_and_exposes_what_the_adapter_and_material_drive()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            Assert.IsNotNull(shader, ShaderPath);
            Assert.IsTrue(shader.isSupported);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
            var errors = ShaderUtil.GetShaderMessages(shader).Where(m => m.severity == ShaderCompilerMessageSeverity.Error).ToArray();
            Assert.IsEmpty(errors, string.Join("\n", errors.Select(e => e.message)));
            foreach (var name in new[] { "_DeepColor", "_ShallowColor", "_FoamColor", "_Fade", "_Seed", "_FlowSpeed", "_Steps", "_SnapResolution" })
                Assert.GreaterOrEqual(shader.FindPropertyIndex(name), 0, name);
        }

        [Test]
        public void Shader_is_alpha_blended_two_sided_and_reuses_the_shared_psx_snap()
        {
            var text = System.IO.File.ReadAllText(ShaderPath);
            StringAssert.Contains("Blend SrcAlpha OneMinusSrcAlpha", text);
            StringAssert.Contains("ZWrite Off", text);
            StringAssert.Contains("Cull Off", text);
            StringAssert.Contains(SharedPath, text);
            StringAssert.Contains("WindShield_Snap_float", text);
            StringAssert.DoesNotContain("float WS_Hash", text, "no duplicated noise");
        }

        [Test]
        public void Streams_flow_along_u_around_the_orb_and_not_up_the_strip()
        {
            var text = System.IO.File.ReadAllText(ShaderPath);
            StringAssert.Contains("_FlowSpeed", text);
            StringAssert.DoesNotContain("_RiseSpeed", text, "water does not rise");
            Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(text, @"p\.x\s*-\s*phase"),
                "the noise slides along its x axis (U) as the phase advances");
            Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(text, @"p\.y\s*-\s*phase"), "and never along y (V)");
        }

        [Test]
        public void Shader_wraps_time_before_the_speed_and_flows_through_a_wrapped_phase()
        {
            var text = System.IO.File.ReadAllText(ShaderPath);
            StringAssert.Contains("fmod(_Time.y, 100.0)", text, "time is wrapped before it is multiplied by the speed");
            StringAssert.Contains("frac(", text, "the flow phase is wrapped to stay precise on WebGL");
            Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(text, @"_Time\.y").Count, "no raw time anywhere else");
        }

        [Test]
        public void The_time_wrap_is_seamless_for_the_material_flow_speed()
        {
            // The flow-map phase is frac(wrapped time * speed) and the second layer runs at an integer multiple, so the
            // 100 s wrap is invisible exactly when speed * 100 is a whole number of cycles.
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(material, MaterialPath);
            double cycles = material.GetFloat("_FlowSpeed") * 100.0;
            Assert.Greater(cycles, 0.0);
            Assert.AreEqual(System.Math.Round(cycles), cycles, 1e-3, "_FlowSpeed * 100 must be a whole number of cycles");
        }

        [Test]
        public void Material_uses_the_band_shader_with_the_water_orb_colours()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            var orb = AssetDatabase.LoadAssetAtPath<Material>(OrbMaterialPath);
            Assert.IsNotNull(material, MaterialPath);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath), material.shader);
            foreach (var name in new[] { "_DeepColor", "_ShallowColor" })
            {
                Color a = orb.GetColor(name), b = material.GetColor(name);
                Assert.AreEqual(a.r, b.r, 1e-3f, name + ".r");
                Assert.AreEqual(a.g, b.g, 1e-3f, name + ".g");
                Assert.AreEqual(a.b, b.b, 1e-3f, name + ".b");
            }
            var foam = material.GetColor("_FoamColor");
            Assert.Greater(foam.r + foam.g + foam.b, 2.4f, "foam is nearly white");
            Assert.GreaterOrEqual(material.GetFloat("_Steps"), 2f);
            Assert.Greater(material.GetFloat("_FlowSpeed"), 0f, "the water flows");
        }
    }
}

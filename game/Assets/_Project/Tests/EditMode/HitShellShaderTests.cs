using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The hit shell's look: a Shader Graph that inflates the target's own mesh a little, shows a noisy sphere of
    // spell pattern around the hit point that grows with _Progress and fades with _Fade, and one material per
    // element (fire first). The graph math lives in HitShellCore.hlsl; the PSX snap is the wind shield's shared include.
    public class HitShellShaderTests
    {
        private const string GraphPath = "Assets/_Project/VFX/HitShell/Shaders/SG_HitShell.shadergraph";
        private const string IncludePath = "Assets/_Project/VFX/HitShell/Shaders/HitShellCore.hlsl";
        private const string SharedPath = "Assets/_Project/VFX/WindShield/Shaders/WindShieldShared.hlsl";
        private const string FireMaterialPath = "Assets/_Project/VFX/HitShell/Materials/M_HitShell_Fire.mat";

        private static Shader LoadGraph()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(GraphPath);
            Assert.IsNotNull(shader, GraphPath);
            return shader;
        }

        [Test]
        public void Shader_graph_exists_and_compiles_without_errors()
        {
            var shader = LoadGraph();
            Assert.IsTrue(shader.isSupported, "supported");
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader), "ShaderHasError");
            var errors = ShaderUtil.GetShaderMessages(shader).Where(m => m.severity == ShaderCompilerMessageSeverity.Error).ToArray();
            Assert.IsEmpty(errors, string.Join("\n", errors.Select(e => e.message)));
        }

        [Test]
        public void Shader_graph_math_lives_in_an_include_that_reuses_the_shared_wind_include()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Object>(IncludePath), IncludePath);
            StringAssert.Contains(AssetDatabase.AssetPathToGUID(IncludePath), System.IO.File.ReadAllText(GraphPath),
                "the graph's Custom Function nodes reference the include by GUID");
            StringAssert.Contains(SharedPath, System.IO.File.ReadAllText(IncludePath), "no duplicated noise / snap code");
        }

        [Test]
        public void Shader_graph_exposes_the_properties_the_component_and_material_drive()
        {
            var shader = LoadGraph();
            foreach (var name in new[] { "_Inflate", "_HitPoint", "_Progress", "_Fade", "_Seed", "_MaxRadius", "_EdgeNoise",
                "_FlowDir", "_FlowSpeed", "_ColorA", "_ColorB", "_RimPower", "_PatternScale", "_AlphaSteps", "_SnapResolution" })
                Assert.GreaterOrEqual(shader.FindPropertyIndex(name), 0, name);
        }

        [Test]
        public void Shader_graph_is_additive_transparent()
        {
            var text = System.IO.File.ReadAllText(GraphPath);
            StringAssert.Contains("\"m_SurfaceType\": 1", text);
            StringAssert.Contains("\"m_AlphaMode\": 2", text);
            StringAssert.Contains("\"m_CastShadows\": false", text);
        }

        [Test]
        public void Fire_material_uses_the_graph_with_an_orange_to_yellow_rising_flow()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(FireMaterialPath);
            Assert.IsNotNull(material, FireMaterialPath);
            Assert.AreEqual(LoadGraph(), material.shader);
            var a = material.GetColor("_ColorA");
            var b = material.GetColor("_ColorB");
            Assert.Greater(a.r, a.g, "A is orange/red");
            Assert.Greater(a.g, a.b);
            Assert.Greater(b.g, a.g, "B is yellower than A");
            Assert.Greater(material.GetVector("_FlowDir").y, 0.5f, "flames rise");
            Assert.Greater(material.GetFloat("_FlowSpeed"), 0f);
            Assert.Greater(material.GetFloat("_MaxRadius"), 0.2f);
            Assert.Greater(material.GetFloat("_Inflate"), 0f);
            Assert.AreEqual(0f, material.GetFloat("_Progress"), "driven per hit by HitShell");
        }
    }
}

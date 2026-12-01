using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The fire orb look: a Shader Graph over the air shield's smooth sphere. The flame noise is sampled from the
    // object-space direction (no UVs, no pole pinch), rises over time through a wrapped phase, and is posterised
    // (PSX). The math lives in FireOrbCore.hlsl, which reuses the wind shield's shared noise and vertex snap.
    public class FireOrbShaderTests
    {
        private const string GraphPath = "Assets/_Project/VFX/FireOrb/Shaders/SG_FireOrb.shadergraph";
        private const string IncludePath = "Assets/_Project/VFX/FireOrb/Shaders/FireOrbCore.hlsl";
        private const string SharedPath = "Assets/_Project/VFX/WindShield/Shaders/WindShieldShared.hlsl";
        private const string MaterialPath = "Assets/_Project/VFX/FireOrb/Materials/M_FireOrb.mat";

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
            var include = System.IO.File.ReadAllText(IncludePath);
            StringAssert.Contains(SharedPath, include);
            StringAssert.DoesNotContain("float WS_Hash", include, "no duplicated noise");
            StringAssert.DoesNotContain("TransformObjectToHClip", include, "no duplicated snap");
        }

        [Test]
        public void Include_samples_noise_from_the_object_space_direction_and_wraps_the_flow_phase()
        {
            var include = System.IO.File.ReadAllText(IncludePath);
            StringAssert.Contains("normalize(positionOS)", include);
            StringAssert.DoesNotContain("TEXCOORD", include, "no UVs");
            StringAssert.Contains("frac(", include, "the flow phase is wrapped to stay precise on WebGL");
        }

        [Test]
        public void Shader_graph_exposes_the_properties_the_material_drives()
        {
            var shader = LoadGraph();
            foreach (var name in new[] { "_CoreColor", "_MidColor", "_EdgeColor", "_FlowSpeed", "_NoiseScale", "_RimPower",
                "_RimStrength", "_ColorSteps", "_AlphaSteps", "_TipFade", "_SnapResolution" })
                Assert.GreaterOrEqual(shader.FindPropertyIndex(name), 0, name);
        }

        [Test]
        public void Shader_graph_is_additive_transparent_without_shadows()
        {
            var text = System.IO.File.ReadAllText(GraphPath);
            StringAssert.Contains("\"m_SurfaceType\": 1", text);
            StringAssert.Contains("\"m_AlphaMode\": 2", text);
            StringAssert.Contains("\"m_CastShadows\": false", text);
        }

        [Test]
        public void Material_uses_the_graph_with_a_core_to_edge_fire_ramp()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(material, MaterialPath);
            Assert.AreEqual(LoadGraph(), material.shader);

            var core = material.GetColor("_CoreColor");
            var mid = material.GetColor("_MidColor");
            var edge = material.GetColor("_EdgeColor");
            Assert.Greater(core.g, mid.g, "the core is yellower than the middle");
            Assert.Greater(mid.g, edge.g, "the middle is yellower than the edge");
            Assert.Greater(core.r + core.g + core.b, mid.r + mid.g + mid.b, "the core is the brightest");
            Assert.Greater(edge.r, edge.g, "the edge is red");
            Assert.Greater(edge.r, edge.b);
            Assert.Greater(material.GetFloat("_FlowSpeed"), 0f, "flames rise");
            Assert.GreaterOrEqual(material.GetFloat("_ColorSteps"), 2f);
            Assert.GreaterOrEqual(material.GetFloat("_AlphaSteps"), 2f);
        }

        [Test]
        public void Float_properties_are_plain_floats_so_the_inspector_does_not_clamp_them_to_0_1()
        {
            var shader = LoadGraph();
            foreach (var name in new[] { "_FlowSpeed", "_NoiseScale", "_RimPower", "_RimStrength", "_ColorSteps", "_AlphaSteps", "_TipFade" })
            {
                int index = shader.FindPropertyIndex(name);
                Assert.GreaterOrEqual(index, 0, name);
                Assert.AreEqual(UnityEngine.Rendering.ShaderPropertyType.Float, shader.GetPropertyType(index), name + " must not be a Range slider");
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.AreEqual(3.6f, material.GetFloat("_NoiseScale"), 1e-4f);
            Assert.AreEqual(2.5f, material.GetFloat("_RimPower"), 1e-4f);
            Assert.AreEqual(4f, material.GetFloat("_ColorSteps"), 1e-4f);
            Assert.AreEqual(5f, material.GetFloat("_AlphaSteps"), 1e-4f);
        }
    }
}

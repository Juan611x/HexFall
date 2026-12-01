using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The water orb look: a Shader Graph over the air shield's smooth sphere. Bright caustic lines (Voronoi cell borders)
    // are sampled from the object-space direction (no UVs, no pole pinch) and move through a wrapped phase; the surface
    // wobbles a little (vertex stage, before the shared PSX snap) and colour and alpha are posterised. The math lives in
    // WaterOrbCore.hlsl, which reuses the wind shield's shared noise and vertex snap.
    public class WaterOrbShaderTests
    {
        private const string GraphPath = "Assets/_Project/VFX/WaterOrb/Shaders/SG_WaterOrb.shadergraph";
        private const string IncludePath = "Assets/_Project/VFX/WaterOrb/Shaders/WaterOrbCore.hlsl";
        private const string SharedPath = "Assets/_Project/VFX/WindShield/Shaders/WindShieldShared.hlsl";
        private const string MaterialPath = "Assets/_Project/VFX/WaterOrb/Materials/M_WaterOrb.mat";

        private static readonly string[] Floats =
        {
            "_FlowSpeed", "_CausticScale", "_CausticWidth", "_CausticStrength", "_RimPower", "_RimStrength", "_BodyAlpha",
            "_ColorSteps", "_AlphaSteps", "_WobbleAmplitude", "_WobbleSpeed", "_WobbleFrequency"
        };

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
        public void Graph_wobbles_the_vertices_and_then_runs_the_shared_snap()
        {
            var graph = System.IO.File.ReadAllText(GraphPath);
            StringAssert.Contains("\"m_FunctionName\": \"WaterOrb_Surface\"", graph);
            StringAssert.Contains("\"m_FunctionName\": \"WaterOrb_Wobble\"", graph);
            StringAssert.Contains("\"m_FunctionName\": \"WindShield_Snap\"", graph);
            var include = System.IO.File.ReadAllText(IncludePath);
            StringAssert.Contains("void WaterOrb_Wobble_float", include);
            StringAssert.Contains("void WaterOrb_Surface_float", include);
        }

        [Test]
        public void Include_draws_caustics_from_voronoi_borders_sampled_from_the_object_space_direction()
        {
            var include = System.IO.File.ReadAllText(IncludePath);
            StringAssert.Contains("normalize(positionOS)", include);
            StringAssert.DoesNotContain("TEXCOORD", include, "no UVs");
            StringAssert.Contains("Voronoi", include);
            StringAssert.Contains("frac(", include, "the animation phase is wrapped to stay precise on WebGL");
        }

        [Test]
        public void Include_wraps_time_before_it_is_multiplied_by_a_speed()
        {
            var include = System.IO.File.ReadAllText(IncludePath);
            StringAssert.Contains("#define WATERORB_TIME_WRAP 100.0", include);
            var wraps = System.Text.RegularExpressions.Regex.Matches(include, @"fmod\(\s*_Time\.y\s*,\s*WATERORB_TIME_WRAP\s*\)");
            Assert.AreEqual(2, wraps.Count, "the surface and the wobble both wrap time (fmod 100 s) before any speed multiplies it");
            Assert.AreEqual(wraps.Count, System.Text.RegularExpressions.Regex.Matches(include, @"_Time\.y").Count, "no raw time anywhere else");
        }

        [Test]
        public void The_time_wrap_is_seamless_for_the_material_speeds()
        {
            // The animation is periodic in whole cycles (sin(2 pi (phase + k)) with integer harmonics), and time wraps
            // every 100 s, so the wrap is invisible exactly when speed * 100 is a whole number of cycles.
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(material, MaterialPath);
            foreach (var name in new[] { "_FlowSpeed", "_WobbleSpeed" })
            {
                double cycles = material.GetFloat(name) * 100.0;
                Assert.Greater(cycles, 0.0, name);
                Assert.AreEqual(System.Math.Round(cycles), cycles, 1e-3, name + " * 100 must be a whole number of cycles");
            }
        }

        [Test]
        public void Shader_graph_exposes_the_properties_the_material_drives()
        {
            var shader = LoadGraph();
            foreach (var name in new[] { "_DeepColor", "_ShallowColor", "_CausticColor", "_RimColor", "_SnapResolution" }.Concat(Floats))
                Assert.GreaterOrEqual(shader.FindPropertyIndex(name), 0, name);
        }

        [Test]
        public void Float_properties_are_plain_floats_so_the_inspector_does_not_clamp_them_to_0_1()
        {
            var shader = LoadGraph();
            foreach (var name in Floats)
            {
                int index = shader.FindPropertyIndex(name);
                Assert.GreaterOrEqual(index, 0, name);
                Assert.AreEqual(UnityEngine.Rendering.ShaderPropertyType.Float, shader.GetPropertyType(index), name + " must not be a Range slider");
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.AreEqual(3f, material.GetFloat("_CausticScale"), 1e-4f);
            Assert.AreEqual(3.2f, material.GetFloat("_RimPower"), 1e-4f);
            Assert.AreEqual(5f, material.GetFloat("_ColorSteps"), 1e-4f);
            Assert.AreEqual(5f, material.GetFloat("_AlphaSteps"), 1e-4f);
        }

        [Test]
        public void Shader_graph_is_alpha_blended_transparent_without_shadows()
        {
            var text = System.IO.File.ReadAllText(GraphPath);
            StringAssert.Contains("\"m_SurfaceType\": 1", text);
            StringAssert.Contains("\"m_AlphaMode\": 0", text, "alpha blended: a translucent water ball, not additive light");
            StringAssert.Contains("\"m_CastShadows\": false", text);
            StringAssert.Contains("\"m_ZWriteControl\": 2", text, "no depth write");
        }

        [Test]
        public void Material_uses_the_graph_with_a_deep_blue_body_and_bright_caustics_and_rim()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(material, MaterialPath);
            Assert.AreEqual(LoadGraph(), material.shader);

            var deep = material.GetColor("_DeepColor");
            var shallow = material.GetColor("_ShallowColor");
            var caustic = material.GetColor("_CausticColor");
            var rim = material.GetColor("_RimColor");
            Assert.Greater(deep.b, deep.g, "deep water is blue");
            Assert.Greater(deep.b, deep.r * 3f);
            Assert.Less(deep.r + deep.g + deep.b, shallow.r + shallow.g + shallow.b, "deep is darker than shallow");
            Assert.Greater(shallow.b, shallow.r, "shallow is still blue");
            Assert.Greater(caustic.r + caustic.g + caustic.b, shallow.r + shallow.g + shallow.b, "caustic lines are the brightest body colour");
            Assert.Greater(rim.r, 0.9f, "white rim");
            Assert.Greater(rim.g, 0.9f);
            Assert.Greater(rim.b, 0.9f);
            Assert.Greater(material.GetFloat("_FlowSpeed"), 0f, "caustics move");
            Assert.Greater(material.GetFloat("_WobbleAmplitude"), 0f, "the surface wobbles");
            Assert.LessOrEqual(material.GetFloat("_WobbleAmplitude"), 0.08f, "small amplitude");
            Assert.That(material.GetFloat("_BodyAlpha"), Is.InRange(0.2f, 0.9f), "translucent");
            Assert.GreaterOrEqual(material.GetFloat("_ColorSteps"), 2f);
            Assert.GreaterOrEqual(material.GetFloat("_AlphaSteps"), 2f);
        }
    }
}

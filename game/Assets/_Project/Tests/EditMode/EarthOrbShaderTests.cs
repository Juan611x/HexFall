using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The earth orb look: a Shader Graph over the air shield's smooth sphere, OPAQUE (a solid rock does not need
    // blending, and an opaque sphere sorts correctly with the orbiting chunks and the particles). Dark brown/grey rock
    // with glowing amber cracks (Voronoi cell borders sampled from the object-space direction: no UVs, no pole pinch),
    // cracks that pulse slowly, facets from screen-space derivatives and a small static vertex roughness, posterised.
    // The math lives in EarthOrbCore.hlsl, which reuses the wind shield's shared noise/snap and the shared Voronoi helpers.
    public class EarthOrbShaderTests
    {
        private const string GraphPath = "Assets/_Project/VFX/EarthOrb/Shaders/SG_EarthOrb.shadergraph";
        private const string IncludePath = "Assets/_Project/VFX/EarthOrb/Shaders/EarthOrbCore.hlsl";
        private const string SharedPath = "Assets/_Project/VFX/WindShield/Shaders/WindShieldShared.hlsl";
        private const string VoronoiPath = "Assets/_Project/VFX/WindShield/Shaders/OrbVoronoi.hlsl";
        private const string WaterIncludePath = "Assets/_Project/VFX/WaterOrb/Shaders/WaterOrbCore.hlsl";
        private const string MaterialPath = "Assets/_Project/VFX/EarthOrb/Materials/M_EarthOrb.mat";

        private static readonly string[] Floats =
        {
            "_CrackScale", "_CrackWidth", "_CrackStrength", "_PulseSpeed", "_PulseDepth", "_FacetStrength",
            "_RimPower", "_RimStrength", "_ColorSteps", "_RoughAmplitude", "_RoughFrequency", "_RoughSeed"
        };

        private static Shader LoadGraph()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(GraphPath);
            Assert.IsNotNull(shader, GraphPath);
            return shader;
        }

        private static string FunctionBody(string source, string signature)
        {
            int start = source.IndexOf(signature, System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, signature);
            int next = source.IndexOf("\nvoid ", start + signature.Length, System.StringComparison.Ordinal);
            return next < 0 ? source.Substring(start) : source.Substring(start, next - start);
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
        public void Shader_graph_math_lives_in_an_include_that_reuses_the_shared_includes_without_duplicating_them()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Object>(IncludePath), IncludePath);
            StringAssert.Contains(AssetDatabase.AssetPathToGUID(IncludePath), System.IO.File.ReadAllText(GraphPath),
                "the graph's Custom Function nodes reference the include by GUID");
            var include = System.IO.File.ReadAllText(IncludePath);
            StringAssert.Contains(SharedPath, include);
            StringAssert.Contains(VoronoiPath, include);
            StringAssert.DoesNotContain("float WS_Hash", include, "no duplicated noise");
            StringAssert.DoesNotContain("TransformObjectToHClip", include, "no duplicated snap");
            Assert.IsFalse(Regex.IsMatch(include, @"float\s+\w*Voronoi\w*\s*\("), "no duplicated Voronoi helper definition");
        }

        [Test]
        public void The_voronoi_helpers_live_in_one_shared_include_used_by_water_and_earth()
        {
            var shared = System.IO.File.ReadAllText(VoronoiPath);
            StringAssert.Contains("float OrbVoronoi_Edge(", shared);
            StringAssert.Contains("float3 OrbVoronoi_CellPoint(", shared);
            StringAssert.Contains(SharedPath, shared, "the shared include builds on the shared noise hash");
            var water = System.IO.File.ReadAllText(WaterIncludePath);
            StringAssert.Contains(VoronoiPath, water);
            Assert.IsFalse(Regex.IsMatch(water, @"float\s+\w*Voronoi\w*\s*\("), "water no longer defines its own Voronoi helper");
            Assert.IsFalse(ShaderUtil.ShaderHasError(AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/VFX/WaterOrb/Shaders/SG_WaterOrb.shadergraph")),
                "the water orb still compiles after the move");
        }

        [Test]
        public void Graph_roughens_the_vertices_and_then_runs_the_shared_snap()
        {
            var graph = System.IO.File.ReadAllText(GraphPath);
            StringAssert.Contains("\"m_FunctionName\": \"EarthOrb_Surface\"", graph);
            StringAssert.Contains("\"m_FunctionName\": \"EarthOrb_Rough\"", graph);
            StringAssert.Contains("\"m_FunctionName\": \"WindShield_Snap\"", graph);
            var include = System.IO.File.ReadAllText(IncludePath);
            StringAssert.Contains("void EarthOrb_Rough_float", include);
            StringAssert.Contains("void EarthOrb_Surface_float", include);
        }

        [Test]
        public void Vertex_roughness_is_static_and_seeded_not_a_wobble()
        {
            var include = System.IO.File.ReadAllText(IncludePath);
            var body = FunctionBody(include, "void EarthOrb_Rough_float");
            StringAssert.DoesNotContain("_Time", body, "no time in the vertex stage: the offset never moves");
            StringAssert.Contains("seed", body);
            StringAssert.Contains("WS_Noise", body);
        }

        [Test]
        public void Include_draws_cracks_from_voronoi_borders_sampled_from_the_object_space_direction()
        {
            var include = System.IO.File.ReadAllText(IncludePath);
            StringAssert.Contains("normalize(positionOS)", include);
            StringAssert.DoesNotContain("TEXCOORD", include, "no UVs");
            StringAssert.Contains("OrbVoronoi_Edge(", include);
            StringAssert.Contains("ddx(", include, "facets from screen-space derivatives");
            StringAssert.Contains("frac(", include, "the pulse phase is wrapped to stay precise on WebGL");
        }

        [Test]
        public void Include_wraps_time_before_it_is_multiplied_by_a_speed()
        {
            var include = System.IO.File.ReadAllText(IncludePath);
            StringAssert.Contains("#define EARTHORB_TIME_WRAP 100.0", include);
            var wraps = Regex.Matches(include, @"fmod\(\s*_Time\.y\s*,\s*EARTHORB_TIME_WRAP\s*\)");
            Assert.AreEqual(1, wraps.Count, "the surface wraps time (fmod 100 s) before the speed multiplies it");
            Assert.AreEqual(wraps.Count, Regex.Matches(include, @"_Time\.y").Count, "no raw time anywhere else");
        }

        [Test]
        public void The_time_wrap_is_seamless_for_the_material_pulse_speed()
        {
            // The pulse is sin(2 pi (phase + k)) with phase = frac(wrapped time * speed): periodic in whole cycles, and
            // time wraps every 100 s, so the wrap is invisible exactly when speed * 100 is a whole number of cycles.
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(material, MaterialPath);
            double cycles = material.GetFloat("_PulseSpeed") * 100.0;
            Assert.Greater(cycles, 0.0);
            Assert.AreEqual(System.Math.Round(cycles), cycles, 1e-3, "_PulseSpeed * 100 must be a whole number of cycles");
        }

        [Test]
        public void Shader_graph_exposes_the_properties_the_material_drives()
        {
            var shader = LoadGraph();
            foreach (var name in new[] { "_RockDarkColor", "_RockLightColor", "_CrackColor", "_CrackHotColor", "_RimColor", "_SnapResolution" }.Concat(Floats))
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
            Assert.AreEqual(2.6f, material.GetFloat("_CrackScale"), 1e-4f);
            Assert.AreEqual(3f, material.GetFloat("_RimPower"), 1e-4f);
            Assert.AreEqual(4f, material.GetFloat("_ColorSteps"), 1e-4f);
        }

        [Test]
        public void Shader_graph_is_opaque_with_depth_write_and_no_shadows()
        {
            var text = System.IO.File.ReadAllText(GraphPath);
            StringAssert.Contains("\"m_SurfaceType\": 0", text, "opaque: a solid rock");
            StringAssert.Contains("\"m_ZWriteControl\": 0", text, "automatic depth write (on for opaque)");
            StringAssert.Contains("\"m_CastShadows\": false", text);
            StringAssert.DoesNotContain("\"m_SurfaceType\": 1", text);
        }

        [Test]
        public void Material_uses_the_graph_with_dark_brown_grey_rock_and_glowing_amber_cracks()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(material, MaterialPath);
            Assert.AreEqual(LoadGraph(), material.shader);

            var dark = material.GetColor("_RockDarkColor");
            var light = material.GetColor("_RockLightColor");
            var crack = material.GetColor("_CrackColor");
            var hot = material.GetColor("_CrackHotColor");
            Assert.Less(dark.r + dark.g + dark.b, light.r + light.g + light.b, "dark is darker than light");
            Assert.GreaterOrEqual(dark.r, dark.b, "brown/grey rock is warm or neutral, not blue");
            Assert.GreaterOrEqual(light.r, light.b);
            Assert.Less(light.r, 0.6f, "the rock stays dark so the cracks glow");
            Assert.Greater(crack.r, crack.g, "amber: red above green");
            Assert.Greater(crack.g, crack.b, "amber: green above blue");
            Assert.Greater(crack.r, 0.8f);
            Assert.Greater(hot.r + hot.g + hot.b, crack.r + crack.g + crack.b, "the pulse peak is brighter");
            Assert.Greater(material.GetFloat("_PulseSpeed"), 0f, "cracks pulse");
            Assert.LessOrEqual(material.GetFloat("_PulseSpeed"), 0.5f, "slowly");
            Assert.LessOrEqual(material.GetFloat("_RimStrength"), 0.35f, "fresnel stays subtle");
            Assert.That(material.GetFloat("_RoughAmplitude"), Is.InRange(0.01f, 0.1f), "small roughness");
            Assert.GreaterOrEqual(material.GetFloat("_ColorSteps"), 2f);
        }
    }
}

using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The material of the orbiting rock chunks: the hand-written HexFall/EarthChunk shader. It reuses the earth orb's
    // surface function (EarthOrbCore.hlsl: the same rock, facets and glowing cracks, so nothing is duplicated) and adds
    // a per-chunk dissolve driven by _Fade and a per-chunk crack variation from _Seed (set through a MaterialPropertyBlock
    // by RockChunks). Opaque with alpha clip: a chunk dissolves into ember-lit crumbs instead of popping.
    public class EarthChunkShaderTests
    {
        private const string ShaderPath = "Assets/_Project/VFX/EarthOrb/Shaders/EarthChunk.shader";
        private const string MaterialPath = "Assets/_Project/VFX/EarthOrb/Materials/M_EarthChunk.mat";
        private const string OrbMaterialPath = "Assets/_Project/VFX/EarthOrb/Materials/M_EarthOrb.mat";
        private const string CorePath = "Assets/_Project/VFX/EarthOrb/Shaders/EarthOrbCore.hlsl";

        private static Shader LoadShader()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            Assert.IsNotNull(shader, ShaderPath);
            return shader;
        }

        [Test]
        public void Shader_exists_and_compiles_without_errors()
        {
            var shader = LoadShader();
            Assert.AreEqual("HexFall/EarthChunk", shader.name);
            Assert.IsTrue(shader.isSupported);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
            var errors = ShaderUtil.GetShaderMessages(shader).Where(m => m.severity == ShaderCompilerMessageSeverity.Error).ToArray();
            Assert.IsEmpty(errors, string.Join("\n", errors.Select(e => e.message)));
        }

        [Test]
        public void Shader_reuses_the_earth_orb_surface_and_the_shared_snap_without_duplicating_them()
        {
            var text = System.IO.File.ReadAllText(ShaderPath);
            StringAssert.Contains(CorePath, text);
            StringAssert.Contains("EarthOrb_Surface_float", text);
            StringAssert.Contains("WindShield_Snap_float", text);
            StringAssert.DoesNotContain("float WS_Hash", text, "no duplicated noise");
            Assert.IsFalse(Regex.IsMatch(text, @"float\s+\w*Voronoi\w*\s*\("), "no duplicated Voronoi helper");
            Assert.AreEqual(0, Regex.Matches(text, @"_Time\.y").Count, "time is wrapped inside the shared surface function only");
        }

        [Test]
        public void Shader_dissolves_with_the_fade_and_varies_the_cracks_with_the_seed()
        {
            var text = System.IO.File.ReadAllText(ShaderPath);
            StringAssert.Contains("_Fade", text);
            StringAssert.Contains("_Seed", text);
            StringAssert.Contains("clip(", text, "alpha clip dissolve");
            StringAssert.DoesNotContain("Blend SrcAlpha", text, "opaque");
            StringAssert.DoesNotContain("Queue\" = \"Transparent", text);
        }

        [Test]
        public void Material_uses_the_shader_and_has_the_same_rock_and_crack_look_as_the_orb()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(material, MaterialPath);
            Assert.AreEqual(LoadShader(), material.shader);
            var orb = AssetDatabase.LoadAssetAtPath<Material>(OrbMaterialPath);
            Assert.IsNotNull(orb);
            foreach (var name in new[] { "_RockDarkColor", "_RockLightColor", "_CrackColor", "_CrackHotColor", "_RimColor" })
            {
                var a = orb.GetColor(name);
                var b = material.GetColor(name);
                Assert.AreEqual(a.r, b.r, 1e-4f, name + ".r");
                Assert.AreEqual(a.g, b.g, 1e-4f, name + ".g");
                Assert.AreEqual(a.b, b.b, 1e-4f, name + ".b");
            }
            foreach (var name in new[] { "_PulseSpeed", "_PulseDepth", "_RimPower", "_RimStrength", "_ColorSteps" })
                Assert.AreEqual(orb.GetFloat(name), material.GetFloat(name), 1e-5f, name);
            Assert.Less(material.GetFloat("_CrackScale"), orb.GetFloat("_CrackScale"), "coarser cracks than the orb so a small rock still reads as rock, not as a glowing lump");
            Assert.LessOrEqual(material.GetFloat("_CrackStrength"), orb.GetFloat("_CrackStrength"), "fewer cracks glow");
            Assert.AreEqual(1f, material.GetFloat("_FacetStrength"), 1e-5f, "chunks are fully faceted");
            Assert.AreEqual(1f, material.GetFloat("_Fade"), 1e-5f, "fully solid by default");
        }

        [Test]
        public void Material_time_wrap_is_seamless()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(material, MaterialPath);
            double cycles = material.GetFloat("_PulseSpeed") * 100.0;
            Assert.Greater(cycles, 0.0);
            Assert.AreEqual(System.Math.Round(cycles), cycles, 1e-3, "_PulseSpeed * 100 must be a whole number of cycles");
        }
    }
}

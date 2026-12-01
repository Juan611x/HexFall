using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using HexFall.Player.Spells;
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
                "_FlowDir", "_FlowSpeed", "_ColorA", "_ColorB", "_RimPower", "_PatternScale", "_AlphaSteps", "_SnapResolution",
                "_Stretch", "_Cells", "_Swirl" })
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

        // Pattern controls (T5): stretch along the flow, cellular cracks, swirl around the flow axis.

        [Test]
        public void Fire_material_keeps_the_original_pattern_values()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(FireMaterialPath);
            Assert.AreEqual(0.6f, material.GetFloat("_Stretch"), 1e-6f, "the former hard-coded compression");
            Assert.AreEqual(0f, material.GetFloat("_Cells"));
            Assert.AreEqual(0f, material.GetFloat("_Swirl"));
        }

        [Test]
        public void Shader_graph_defaults_reproduce_the_fire_math()
        {
            var shader = LoadGraph();
            Assert.AreEqual(0.6f, shader.GetPropertyDefaultFloatValue(shader.FindPropertyIndex("_Stretch")), 1e-6f);
            Assert.AreEqual(0f, shader.GetPropertyDefaultFloatValue(shader.FindPropertyIndex("_Cells")));
            Assert.AreEqual(0f, shader.GetPropertyDefaultFloatValue(shader.FindPropertyIndex("_Swirl")));
        }

        [Test]
        public void Include_guards_the_vertex_normalize_and_no_longer_hard_codes_the_stretch()
        {
            var text = System.IO.File.ReadAllText(IncludePath);
            StringAssert.Contains("HitShell_SafeNormalize(normalOS)", text, "zero normals fall back to no inflation");
            StringAssert.DoesNotContain("normalize(normalOS)", text, "no raw normalize of the vertex normal");
            StringAssert.DoesNotContain("dot(p, flow) * 0.6", text);
        }

        // One material per element on its spell.

        private const string SpellsFolder = "Assets/_Project/Spells/";
        private const string MaterialsFolder = "Assets/_Project/VFX/HitShell/Materials/";

        private static Material ElementMaterial(string element, string spellName)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "M_HitShell_" + element + ".mat");
            Assert.IsNotNull(material, element);
            Assert.AreEqual(LoadGraph(), material.shader, "uses the hit shell graph");
            var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>(SpellsFolder + spellName + ".asset");
            Assert.AreEqual(material, spell.Effects.hitShellMaterial, spellName);
            Assert.AreEqual(0f, material.GetFloat("_Progress"), "driven per hit by HitShell");
            return material;
        }

        [Test]
        public void Water_material_is_blue_to_white_flowing_down_with_soft_ripples_on_the_water_spell()
        {
            var m = ElementMaterial("Water", "Spell_Water");
            var a = m.GetColor("_ColorA");
            var b = m.GetColor("_ColorB");
            Assert.Greater(a.b, a.r, "A is blue");
            Assert.Greater(a.b, a.g);
            Assert.Greater(b.r, a.r, "B is foam, whiter than A");
            Assert.Less(m.GetVector("_FlowDir").y, -0.5f, "water runs down");
            Assert.Greater(m.GetFloat("_FlowSpeed"), 0f);
            Assert.AreEqual(0f, m.GetFloat("_Cells"));
            Assert.AreEqual(0f, m.GetFloat("_Swirl"));
            Assert.Less(m.GetFloat("_Stretch"), 0.6f, "softer, wider ripples than fire");
        }

        [Test]
        public void Earth_material_is_cracked_ochre_rock_that_barely_flows_on_the_earth_spell()
        {
            var m = ElementMaterial("Earth", "Spell_Earth");
            var a = m.GetColor("_ColorA");
            var b = m.GetColor("_ColorB");
            Assert.Greater(a.r, a.g, "A is brown");
            Assert.Greater(a.g, a.b);
            Assert.Greater(b.r, a.r, "B is the glowing dust");
            Assert.GreaterOrEqual(m.GetFloat("_Cells"), 0.7f, "cracked cells");
            Assert.Less(m.GetFloat("_FlowSpeed"), 0.3f, "almost static");
            Assert.Less(m.GetFloat("_Stretch"), 0.3f);
            Assert.AreEqual(0f, m.GetFloat("_Swirl"));
        }

        [Test]
        public void Air_material_is_thin_pale_teal_swirling_bands_on_the_base_spell()
        {
            var m = ElementMaterial("Air", "Spell_Base");
            var a = m.GetColor("_ColorA");
            Assert.Greater(a.g, a.r, "faint teal tint");
            Assert.Greater(a.r, 0.5f, "near white");
            Assert.Greater(m.GetFloat("_Swirl"), 0f);
            Assert.Greater(m.GetFloat("_Stretch"), 0.6f, "thin bands");
            Assert.AreEqual(0f, m.GetFloat("_Cells"));
            Assert.Less(a.a, AssetDatabase.LoadAssetAtPath<Material>(FireMaterialPath).GetColor("_ColorA").a, "lower alpha than fire");
        }
    }
}

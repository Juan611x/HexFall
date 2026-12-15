using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    public class PsxPostSoftenTests
    {
        private const string ShaderPath = "Assets/_Project/Rendering/Shaders/PSXPost.shader";
        private const string MaterialPath = "Assets/_Project/Rendering/Materials/M_PSXPost.mat";

        [Test]
        public void The_shader_declares_the_ui_soften_property()
        {
            var source = File.ReadAllText(ShaderPath);
            StringAssert.Contains("_UIPsxSoften(\"UI PSX Soften\", Range(0, 1)) = 0", source);
            StringAssert.Contains("float _UIPsxSoften;", source);
        }

        [Test]
        public void The_soften_blend_is_weighted_by_the_ui_alpha_so_scene_pixels_are_unchanged()
        {
            var source = File.ReadAllText(ShaderPath);
            StringAssert.Contains("uiAlpha * _UIPsxSoften", source);
        }

        [Test]
        public void The_material_softens_the_hud_partially()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(material);
            Assert.IsTrue(material.HasProperty("_UIPsxSoften"), "the shader exposes the property");
            var soften = material.GetFloat("_UIPsxSoften");
            Assert.Greater(soften, 0f);
            Assert.Less(soften, 1f);
        }
    }
}

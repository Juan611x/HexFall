using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // HexFall/PSX Terrain blends the four terrain layers with the PSX Lit look. Unity fills _Control and
    // _Splat0.._Splat3 (plus their _ST tiling) from the Terrain at runtime, so the names are a contract.
    public class PsxTerrainShaderTests
    {
        private const string ShaderName = "HexFall/PSX Terrain";
        private const string ShaderPath = "Assets/_Project/Rendering/Shaders/PSXTerrain.shader";
        private const string MaterialPath = "Assets/_Project/Art/Environment/M_Terrain_PSX.mat";

        [Test]
        public void Shader_exists_and_compiles_without_errors()
        {
            var shader = Shader.Find(ShaderName);
            Assert.IsNotNull(shader, "shader " + ShaderName);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader), "shader has compile errors");
            Assert.IsTrue(File.Exists(ShaderPath), ShaderPath);
        }

        [TestCase("_Control")]
        [TestCase("_Splat0")]
        [TestCase("_Splat1")]
        [TestCase("_Splat2")]
        [TestCase("_Splat3")]
        [TestCase("_SnapResolution")]
        [TestCase("_AffineStrength")]
        public void Shader_exposes_the_terrain_layer_and_psx_properties(string property)
        {
            var shader = Shader.Find(ShaderName);
            Assert.IsNotNull(shader, "shader " + ShaderName);
            Assert.GreaterOrEqual(shader.FindPropertyIndex(property), 0, property);
        }

        [TestCase("ForwardLit")]
        [TestCase("ShadowCaster")]
        [TestCase("DepthOnly")]
        public void Shader_has_the_pass(string pass)
        {
            var shader = Shader.Find(ShaderName);
            Assert.IsNotNull(shader, "shader " + ShaderName);
            var material = new Material(shader);
            try { Assert.GreaterOrEqual(material.FindPass(pass), 0, pass); }
            finally { Object.DestroyImmediate(material); }
        }

        [Test]
        public void Material_asset_uses_the_shader()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(material, MaterialPath);
            Assert.AreEqual(ShaderName, material.shader.name);
        }
    }
}

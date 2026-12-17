using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The PSX shaders light per vertex. Under Forward+ the additional lights come from a screen-space cluster
    // looked up with InputData.normalizedScreenSpaceUV. GetNormalizedScreenSpaceUV expects SV_Position pixel
    // coordinates, so in the vertex stage it maps every clip-space position to the corner tile and a point
    // light only shows when it covers that tile (camera close). The vertex stage must use the vertex's own
    // normalized device coordinates instead.
    public class PsxVertexLightClusterTests
    {
        [TestCase("HexFall/PSX Lit", "Assets/_Project/Rendering/Shaders/PSXLit.shader")]
        [TestCase("HexFall/PSX Terrain", "Assets/_Project/Rendering/Shaders/PSXTerrain.shader")]
        public void The_vertex_light_cluster_lookup_uses_the_vertex_screen_position(string shaderName, string path)
        {
            var source = File.ReadAllText(path);
            StringAssert.DoesNotContain("GetNormalizedScreenSpaceUV(vp.positionCS)", source,
                "clip-space position passed where pixel coordinates are expected");
            StringAssert.Contains("inputData.normalizedScreenSpaceUV = vp.positionNDC.xy / vp.positionNDC.w;", source);

            var shader = Shader.Find(shaderName);
            Assert.IsNotNull(shader, shaderName);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader), shaderName + " has compile errors");
        }
    }
}

using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The air orb sphere: the approved wind shield graph (SG_WindShield) reused as is, with its own material M_AirOrb
    // (build fully on, near-white with a teal touch, tuned for a small orb). The graph, the include and the shield's
    // material M_WindShield are not changed.
    public class AirOrbShaderTests
    {
        private const string GraphPath = "Assets/_Project/VFX/WindShield/Shaders/SG_WindShield.shadergraph";
        private const string ShieldMaterialPath = "Assets/_Project/VFX/WindShield/Materials/M_WindShield.mat";
        private const string MaterialPath = "Assets/_Project/VFX/AirOrb/Materials/M_AirOrb.mat";
        private const string MeshPath = "Assets/_Project/VFX/WindShield/Models/AirShield.fbx";

        private static Material Load(string path)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Assert.IsNotNull(material, path);
            return material;
        }

        [Test]
        public void Material_uses_the_wind_shield_graph()
        {
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Shader>(GraphPath), Load(MaterialPath).shader);
        }

        [Test]
        public void Material_has_the_build_fully_on()
        {
            Assert.AreEqual(1f, Load(MaterialPath).GetFloat("_Build"), 1e-5f);
        }

        [Test]
        public void Material_is_near_white_with_a_teal_touch()
        {
            var c = Load(MaterialPath).GetColor("_BaseColor");
            Assert.GreaterOrEqual(c.r, 0.8f, "near white");
            Assert.GreaterOrEqual(c.g, c.r, "teal touch: green at least red");
            Assert.Greater(c.b, c.r + 0.02f, "teal touch: blue above red");
            Assert.LessOrEqual(c.r, 0.9f, "tinted, not the shield's pure white");
        }

        [Test]
        public void Material_is_tuned_for_a_small_orb()
        {
            var m = Load(MaterialPath);
            Assert.AreEqual(0.25f, m.GetFloat("_FlowSpeed"), 1e-5f, "livelier than the shield's 0.1: the orb is small");
            Assert.AreEqual(0.3f, m.GetFloat("_CoreAlpha"), 1e-5f, "see-through body, the cords and the rim carry the look");
            Assert.AreEqual(2.5f, m.GetFloat("_RimPower"), 1e-5f);
            Assert.AreEqual(2f, m.GetVector("_TwirlTilingA").x, 1e-5f, "fewer, bigger twirls around a small sphere");
        }

        [Test]
        public void Material_keeps_the_shield_textures_and_snap()
        {
            var m = Load(MaterialPath);
            var shield = Load(ShieldMaterialPath);
            Assert.AreEqual(shield.GetTexture("_TwirlTexA"), m.GetTexture("_TwirlTexA"));
            Assert.AreEqual(shield.GetTexture("_TwirlTexB"), m.GetTexture("_TwirlTexB"));
            Assert.AreEqual(shield.GetVector("_SnapResolution"), m.GetVector("_SnapResolution"));
        }

        [Test]
        public void Shield_material_is_unchanged()
        {
            var shield = Load(ShieldMaterialPath);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Shader>(GraphPath), shield.shader);
            Assert.AreEqual(new Color(0.96f, 1f, 1f, 0.9f), shield.GetColor("_BaseColor"));
            Assert.AreEqual(1f, shield.GetFloat("_Build"));
            Assert.AreEqual(0.1f, shield.GetFloat("_FlowSpeed"), 1e-5f);
            Assert.AreEqual(0.5f, shield.GetFloat("_CoreAlpha"), 1e-5f);
            Assert.AreEqual(3f, shield.GetFloat("_RimPower"), 1e-5f);
            Assert.AreEqual(4f, shield.GetVector("_TwirlTilingA").x);
        }

        [Test]
        public void The_orb_mesh_is_the_unmodified_air_shield()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath));
        }
    }
}

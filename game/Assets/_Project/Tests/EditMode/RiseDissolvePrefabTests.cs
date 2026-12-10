using System.Linq;
using HexFall.Net;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The networked wizard materializes while it rises: the component sits next to NetworkVitals on the root
    // and the body materials understand the dissolve.
    public class RiseDissolvePrefabTests
    {
        private const string Prefab = "Assets/_Project/Prefabs/Characters/PlayerWizard.prefab";
        private const string Networked = "Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab";

        private static GameObject Load() => AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);

        [Test]
        public void The_networked_wizard_has_the_dissolve_driver_on_its_root_with_the_vitals()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(Networked);

            Assert.IsNotNull(root.GetComponent<RiseDissolveBody>(), "RiseDissolveBody on the root");
            Assert.IsNotNull(root.GetComponent<NetworkVitals>(), "NetworkVitals on the root");
        }

        [Test]
        public void The_wizard_body_has_renderers_that_take_the_cut()
        {
            var driven = Load().GetComponentsInChildren<Renderer>(true)
                .Where(r => r.sharedMaterials.Any(m => m != null && m.HasProperty("_DissolveY")))
                .ToArray();

            Assert.IsNotEmpty(driven);
            Assert.IsTrue(driven.Any(r => r is SkinnedMeshRenderer), "the skinned body takes the cut");
        }
    }
}

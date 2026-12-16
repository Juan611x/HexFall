using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.Tests
{
    // Unity logs "Particle Velocity curves must all be in the same mode" or "Particle Orbital Velocity
    // curves must all be in the same mode" at runtime when the curves of an enabled velocity-over-lifetime
    // module mix modes (for example Constant next to TwoConstants). Every project prefab keeps the linear,
    // orbital and orbital-offset curves on one mode. Radial is a single curve and may differ.
    public class ParticleVelocityCurveModeTests
    {
        private static IEnumerable<string> Mismatches()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                foreach (var ps in prefab.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var v = ps.velocityOverLifetime;
                    if (!v.enabled) continue;
                    var modes = new[]
                    {
                        v.x.mode, v.y.mode, v.z.mode,
                        v.orbitalX.mode, v.orbitalY.mode, v.orbitalZ.mode,
                        v.orbitalOffsetX.mode, v.orbitalOffsetY.mode, v.orbitalOffsetZ.mode,
                    };
                    foreach (var mode in modes)
                    {
                        if (mode == modes[0]) continue;
                        yield return $"{path} :: {ps.name} ({string.Join(", ", modes)})";
                        break;
                    }
                }
            }
        }

        [Test]
        public void EveryPrefabVelocityModuleKeepsItsCurvesOnOneMode()
        {
            var mismatches = new List<string>(Mismatches());
            Assert.IsEmpty(mismatches, string.Join("\n", mismatches));
        }
    }
}

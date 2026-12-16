using System.Collections.Generic;
using HexFall.Player;
using HexFall.Player.Locomotion;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The PlayerBlocker layer holds invisible guards that stop the player but never a spell or an aim ray.
    public class PlayerBlockerLayerTests
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Characters/PlayerWizard.prefab";

        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private GameObject Box(string name, Vector3 at, Vector3 size, int layer)
        {
            var go = new GameObject(name) { layer = layer };
            _made.Add(go);
            go.transform.position = at;
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        [Test]
        public void TheLayerIsNamedInTheProjectSettings()
        {
            Assert.AreEqual("PlayerBlocker", LayerMask.LayerToName(CollisionLayers.PlayerBlocker));
        }

        [Test]
        public void TheSpellMaskExcludesOnlyThePlayerBlockerLayer()
        {
            Assert.AreEqual(0, CollisionLayers.SpellHitMask & (1 << CollisionLayers.PlayerBlocker));
            Assert.AreNotEqual(0, CollisionLayers.SpellHitMask & 1);
        }

        [Test]
        public void ABeamPassesThroughAGuardAndStopsAtTheWallBehindIt()
        {
            Box("Guard", new Vector3(0f, 0f, 5f), Vector3.one, CollisionLayers.PlayerBlocker);
            Box("Wall", new Vector3(0f, 0f, 10f), Vector3.one, 0);
            var owner = new GameObject("Owner");
            _made.Add(owner);
            Physics.SyncTransforms();

            var beam = BeamCast.Trace(owner, Vector3.zero, Vector3.forward, 30f, out _);

            Assert.IsTrue(beam.Hit);
            Assert.AreEqual(9.5f, beam.Length, 1e-3f);
        }

        [Test]
        public void ABeamAtOnlyAGuardReachesItsFullRange()
        {
            Box("Guard", new Vector3(0f, 0f, 5f), Vector3.one, CollisionLayers.PlayerBlocker);
            var owner = new GameObject("Owner");
            _made.Add(owner);
            Physics.SyncTransforms();

            var beam = BeamCast.Trace(owner, Vector3.zero, Vector3.forward, 30f, out _);

            Assert.IsFalse(beam.Hit);
        }

        [Test]
        public void AProjectileSweepPassesThroughAGuardAndHitsTheWallBehindIt()
        {
            Box("Guard", new Vector3(0f, 0f, 5f), Vector3.one, CollisionLayers.PlayerBlocker);
            var wall = Box("Wall", new Vector3(0f, 0f, 10f), Vector3.one, 0);
            var owner = new GameObject("Owner");
            _made.Add(owner);
            Physics.SyncTransforms();

            var found = ProjectileSweep.TryNearest(owner, Vector3.zero, Vector3.forward, 30f, 0.1f, out var hit);

            Assert.IsTrue(found);
            Assert.AreSame(wall.transform, hit.collider.transform);
        }

        [Test]
        public void AProjectileSweepAtOnlyAGuardHitsNothing()
        {
            Box("Guard", new Vector3(0f, 0f, 5f), Vector3.one, CollisionLayers.PlayerBlocker);
            var owner = new GameObject("Owner");
            _made.Add(owner);
            Physics.SyncTransforms();

            Assert.IsFalse(ProjectileSweep.TryNearest(owner, Vector3.zero, Vector3.forward, 30f, 0.1f, out _));
        }

        [Test]
        public void TheAimRayPassesThroughAGuard()
        {
            var wizard = new GameObject("Wizard");
            _made.Add(wizard);
            var combat = wizard.AddComponent<PlayerCombat>();
            var camGo = new GameObject("Cam");
            _made.Add(camGo);
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            Box("Guard", new Vector3(0f, 0f, 0f), Vector3.one, CollisionLayers.PlayerBlocker);
            Box("Wall", new Vector3(0f, 0f, 5f), Vector3.one, 0);
            Physics.SyncTransforms();

            Assert.AreEqual(4.5f, combat.AimPointFrom(cam).z, 1e-3f);
        }

        [Test]
        public void ALedgeProbeWithTheMotorMaskDoesNotClimbOverAGuardedWall()
        {
            var climb = new ClimbSettings();
            Box("Floor", new Vector3(0f, -0.5f, 5f), new Vector3(20f, 1f, 20f), 0);
            Box("Wall", new Vector3(0f, 0.5f, 0.7f), new Vector3(4f, 1f, 0.4f), 0);
            Box("Guard", new Vector3(0f, 5.5f, 0.7f), new Vector3(4f, 10f, 0.4f), CollisionLayers.PlayerBlocker);
            Physics.SyncTransforms();
            var mask = (LayerMask)(1 | (1 << CollisionLayers.PlayerBlocker));
            var probe = new LedgeProbe(mask, 0.28f, 45f, climb, new LocomotionSettings().crouchHeight, null);

            var ledge = probe.Measure(Vector3.zero, Vector3.forward);

            Assert.AreNotEqual(ClimbKind.ClimbOver, LedgeClassifier.Classify(ledge, climb));
        }

        [Test]
        public void ThePlayerPrefabMotorSeesTheGuardLayer()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            var motor = prefab.GetComponentInChildren<PlayerMotor>(true);

            Assert.AreNotEqual(0, motor.GroundLayers.value & (1 << CollisionLayers.PlayerBlocker));
            Assert.AreNotEqual(0, motor.GroundLayers.value & 1);
        }

        [Test]
        public void TheMotorsDefaultGroundMaskSeesTheGuardLayer()
        {
            var go = new GameObject("Motor");
            _made.Add(go);
            go.SetActive(false);
            var motor = go.AddComponent<PlayerMotor>();

            Assert.AreNotEqual(0, motor.GroundLayers.value & (1 << CollisionLayers.PlayerBlocker));
        }
    }
}

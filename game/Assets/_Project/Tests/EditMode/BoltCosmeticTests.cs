using System.Collections.Generic;
using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // The bolt's cosmetic modes for a networked game: the caster's own prediction (flies and shows its impact,
    // never damages) and a replica of someone else's shot (flies until the server cuts it).
    public class BoltCosmeticTests
    {
        private readonly List<Object> _made = new List<Object>();

        private sealed class Dummy : MonoBehaviour, IDamageable
        {
            public int Hits;
            public void TakeHit(HitInfo hit) => Hits++;
        }

        [TearDown]
        public void TearDown()
        {
            BoltPool.Clear();
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private T Track<T>(T o) where T : Object
        {
            _made.Add(o);
            return o;
        }

        private static SpellDefinition.ProjectileSettings Flat(float speed = 10f) => new SpellDefinition.ProjectileSettings
        {
            speed = speed, weight = 0f, drag = 0f, curveDegreesPerSecond = 0f, sizeScale = 1f, lifetimeSeconds = 3f,
        };

        private Bolt NewBolt()
        {
            var go = Track(new GameObject("Bolt"));
            go.AddComponent<MeshRenderer>();
            return go.AddComponent<Bolt>();
        }

        private Dummy WallAt(float z)
        {
            var go = Track(new GameObject("Wall"));
            go.transform.position = new Vector3(0f, 0f, z);
            go.AddComponent<BoxCollider>().size = new Vector3(4f, 4f, 0.2f);
            Physics.SyncTransforms();
            return go.AddComponent<Dummy>();
        }

        [Test]
        public void A_cosmetic_bolt_ends_at_a_target_without_damaging_it()
        {
            var wall = WallAt(2f);
            var bolt = NewBolt();
            bolt.Launch(null, Vector3.forward, Flat(), 18, null, 0f, BoltMode.Cosmetic);

            for (var i = 0; i < 20 && bolt != null && bolt.IsFlying; i++) bolt.Advance(0.1f);

            Assert.AreEqual(0, wall.Hits, "a cosmetic bolt never damages");
            Assert.IsTrue(bolt == null || !bolt.IsFlying, "it still ends at the wall");
        }

        [Test]
        public void A_live_bolt_still_damages_the_target()
        {
            var wall = WallAt(2f);
            var bolt = NewBolt();
            bolt.Launch(null, Vector3.forward, Flat(), 18, null);

            for (var i = 0; i < 20 && bolt != null && bolt.IsFlying; i++) bolt.Advance(0.1f);

            Assert.AreEqual(1, wall.Hits);
        }

        [Test]
        public void A_replica_flies_through_a_wall_until_it_is_cut()
        {
            var wall = WallAt(2f);
            var bolt = NewBolt();
            bolt.Launch(null, Vector3.forward, Flat(), 0, null, 0f, BoltMode.Replica);

            for (var i = 0; i < 5; i++) bolt.Advance(0.1f);

            Assert.IsTrue(bolt.IsFlying, "a replica does not sweep: only the server's hit ends it");
            Assert.AreEqual(5f, bolt.transform.position.z, 1e-3f);
            Assert.AreEqual(0, wall.Hits);
        }

        [Test]
        public void A_replica_ends_at_the_end_of_its_lifetime()
        {
            var bolt = NewBolt();
            bolt.Launch(null, Vector3.forward, Flat(), 0, null, 0f, BoltMode.Replica);

            for (var i = 0; i < 40 && bolt != null && bolt.IsFlying; i++) bolt.Advance(0.1f);

            Assert.IsTrue(bolt == null || !bolt.IsFlying);
        }

        [Test]
        public void The_server_hit_cuts_a_flying_bolt_at_the_hit_point()
        {
            var bolt = NewBolt();
            bolt.Launch(null, Vector3.forward, Flat(), 0, null, 0f, BoltMode.Replica);
            var id = bolt.LaunchId;
            bolt.Advance(0.1f);

            Assert.IsTrue(bolt.CutAt(id, new Vector3(0f, 0f, 3f), Vector3.back, true));

            Assert.IsTrue(bolt == null || !bolt.IsFlying);
        }

        [Test]
        public void A_cut_for_an_earlier_flight_of_a_reused_bolt_is_ignored()
        {
            var bolt = NewBolt();
            bolt.Launch(null, Vector3.forward, Flat(), 0, null, 0f, BoltMode.Replica);
            var first = bolt.LaunchId;
            bolt.Launch(null, Vector3.forward, Flat(), 0, null, 0f, BoltMode.Replica);

            Assert.AreNotEqual(first, bolt.LaunchId);
            Assert.IsFalse(bolt.CutAt(first, Vector3.zero, Vector3.back, false));
            Assert.IsTrue(bolt.IsFlying);
        }

        [Test]
        public void A_cut_after_the_bolt_already_ended_does_nothing()
        {
            var bolt = NewBolt();
            bolt.Launch(null, Vector3.forward, Flat(), 0, null, 0f, BoltMode.Replica);
            var id = bolt.LaunchId;
            Assert.IsTrue(bolt.CutAt(id, Vector3.zero, Vector3.back, false));
            if (bolt != null) Assert.IsFalse(bolt.CutAt(id, Vector3.zero, Vector3.back, false));
        }

        [Test]
        public void A_cancelled_bolt_disappears_without_an_impact()
        {
            var bolt = NewBolt();
            bolt.Launch(null, Vector3.forward, Flat(), 0, null, 0f, BoltMode.Cosmetic);
            var id = bolt.LaunchId;

            Assert.IsTrue(bolt.Cancel(id));
            Assert.IsTrue(bolt == null || !bolt.IsFlying);
        }

        [Test]
        public void A_replica_joins_its_flight_where_the_server_already_has_it()
        {
            var bolt = NewBolt();
            bolt.transform.position = Vector3.zero;
            bolt.Launch(null, Vector3.forward, Flat(10f), 0, null, 0f, BoltMode.Replica, 0.5f);

            Assert.AreEqual(5f, bolt.transform.position.z, 1e-3f, "0.5 s at 10 m/s");
        }

        [Test]
        public void Every_launch_gets_a_new_launch_id()
        {
            var bolt = NewBolt();
            bolt.Launch(null, Vector3.forward, Flat(), 0, null);
            var first = bolt.LaunchId;
            bolt.Launch(null, Vector3.forward, Flat(), 0, null);
            Assert.AreNotEqual(first, bolt.LaunchId);
        }
    }
}

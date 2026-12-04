using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using HexFall.Player.Actions;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // The seam a networked game uses to take over PlayerCombat: shots, channels and parries go to a relay (the
    // server) instead of dealing damage here, and the owner only draws cosmetic bolts. With no relay the combat
    // behaves as it always did.
    public class PlayerCombatRelayTests
    {
        private sealed class FakeRelay : ICombatRelay
        {
            public bool Relaying { get; set; } = true;
            public readonly List<(SpellDefinition Spell, Vector3 Origin, Vector3 Direction, float Charge, int Index, Bolt Bolt)> Shots =
                new List<(SpellDefinition, Vector3, Vector3, float, int, Bolt)>();
            public int ChannelStarts;
            public int ChannelEnds;
            public int Parries;

            public ushort ShotFired(SpellDefinition spell, Vector3 origin, Vector3 direction, float charge, int shotIndex, Bolt cosmetic)
            {
                Shots.Add((spell, origin, direction, charge, shotIndex, cosmetic));
                return (ushort)Shots.Count;
            }

            public void ChannelStarted(SpellDefinition spell, Vector3 origin, Vector3 aimPoint) => ChannelStarts++;
            public void ChannelEnded() => ChannelEnds++;
            public void ParryPressed() => Parries++;
            public int ChargeStarts;
            public void ChargeStarted() => ChargeStarts++;
        }

        private sealed class Dummy : MonoBehaviour, IDamageable
        {
            public int Hits;
            public void TakeHit(HitInfo hit) => Hits++;
        }

        private readonly List<Object> _made = new List<Object>();
        private GameObject _go;
        private PlayerCombat _combat;
        private float _time;
        private Dummy _target;

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(target, value);

        [SetUp]
        public void SetUp()
        {
            BoltPool.Clear();
            _time = 100f;
            var boltObject = new GameObject("BoltPrefab");
            boltObject.AddComponent<MeshRenderer>();
            var bolt = boltObject.AddComponent<Bolt>();
            boltObject.SetActive(false);
            _made.Add(boltObject);

            _go = new GameObject("Wizard");
            _go.transform.position = Vector3.zero;
            _combat = _go.AddComponent<PlayerCombat>();
            Set(_combat, "boltPrefab", bolt);
            typeof(PlayerCombat).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_combat, null);
            _combat.ClockOverride = () => _time;
            _combat.AimOverride = () => new Vector3(0f, 0f, 10f);
            _combat.AttackHeldSource = () => true;

            var wall = new GameObject("Wall");
            wall.transform.position = new Vector3(0f, 1.3f, 4f);
            wall.AddComponent<BoxCollider>().size = new Vector3(4f, 4f, 0.2f);
            _target = wall.AddComponent<Dummy>();
            _made.Add(wall);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_go);
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
            foreach (var bolt in Object.FindObjectsByType<Bolt>()) Object.DestroyImmediate(bolt.gameObject);
            BoltPool.Clear();
        }

        private SpellDefinition Spell(CastPattern pattern)
        {
            var spell = ScriptableObject.CreateInstance<SpellDefinition>();
            Set(spell, "pattern", pattern);
            _made.Add(spell);
            return spell;
        }

        private void Advance(float seconds)
        {
            _time += seconds;
            _combat.Step(_time, true);
        }

        private static void FlyBolts(float seconds)
        {
            for (var t = 0f; t < seconds; t += 0.05f)
                foreach (var bolt in Object.FindObjectsByType<Bolt>()) bolt.Advance(0.05f);
        }

        [Test]
        public void With_a_relay_a_shot_is_reported_with_its_origin_direction_and_charge_instead_of_damaging()
        {
            var relay = new FakeRelay();
            _combat.Relay = relay;

            Assert.IsTrue(_combat.Attack());
            Advance(0.25f);
            FlyBolts(0.5f);

            Assert.AreEqual(1, relay.Shots.Count);
            var shot = relay.Shots[0];
            Assert.AreEqual(0, shot.Index);
            Assert.AreEqual(0f, shot.Charge);
            Assert.AreEqual(1f, shot.Direction.magnitude, 1e-4f);
            Assert.Greater(shot.Direction.z, 0.9f, "toward the aim point");
            Assert.AreEqual(0, _target.Hits, "the relay owns damage");
        }

        [Test]
        public void The_relayed_shot_hands_over_a_cosmetic_bolt_so_the_relay_can_cancel_or_cut_it()
        {
            var relay = new FakeRelay();
            _combat.Relay = relay;

            _combat.Attack();
            Advance(0.25f);

            Assert.IsNotNull(relay.Shots[0].Bolt);
            Assert.IsTrue(relay.Shots[0].Bolt.IsFlying);
        }

        [Test]
        public void Without_a_relay_the_shot_damages_locally_as_before()
        {
            _combat.Attack();
            Advance(0.25f);
            FlyBolts(0.5f);

            Assert.AreEqual(1, _target.Hits);
        }

        [Test]
        public void A_relay_that_is_not_relaying_leaves_the_combat_offline()
        {
            var relay = new FakeRelay { Relaying = false };
            _combat.Relay = relay;

            _combat.Attack();
            Advance(0.25f);
            FlyBolts(0.5f);

            Assert.AreEqual(0, relay.Shots.Count);
            Assert.AreEqual(1, _target.Hits);
        }

        [Test]
        public void A_released_charge_reports_the_charge_it_reached()
        {
            var relay = new FakeRelay();
            _combat.Relay = relay;
            var fire = Spell(CastPattern.Charged);
            Set(fire, "charge", new SpellDefinition.ChargeSettings
            {
                maxChargeSeconds = 1f, baseDamage = 20, minSizeScale = 1f, maxSizeScale = 1f, speedScaleAtMax = 1f,
            });
            _combat.SetSpell(fire);

            Assert.IsTrue(_combat.Attack());
            Advance(0.5f);
            _combat.ReleaseAttack();

            Assert.AreEqual(1, relay.Shots.Count);
            Assert.AreEqual(0.5f, relay.Shots[0].Charge, 0.05f);
            Assert.AreSame(fire, relay.Shots[0].Spell);
        }

        [Test]
        public void Starting_a_charge_is_reported_once_and_a_plain_shot_reports_none()
        {
            var relay = new FakeRelay();
            _combat.Relay = relay;
            var fire = Spell(CastPattern.Charged);
            Set(fire, "charge", new SpellDefinition.ChargeSettings
            {
                maxChargeSeconds = 1f, baseDamage = 20, minSizeScale = 1f, maxSizeScale = 1f, speedScaleAtMax = 1f,
            });
            _combat.SetSpell(fire);

            Assert.IsTrue(_combat.Attack());
            Advance(0.5f);
            Assert.AreEqual(1, relay.ChargeStarts);
            _combat.ReleaseAttack();

            _combat.SetSpell(null);
            Advance(1f);
            _combat.Attack();
            Advance(0.25f);
            Assert.AreEqual(1, relay.ChargeStarts, "a single shot does not charge");
        }

        [Test]
        public void A_relayed_channel_reports_start_and_end_and_deals_no_local_ticks()
        {
            var relay = new FakeRelay();
            _combat.Relay = relay;
            var water = Spell(CastPattern.Channel);
            Set(water, "channel", new SpellDefinition.ChannelSettings
            {
                durationSeconds = 2f, ticksPerSecond = 4f, damagePerTick = 5, rangeMeters = 20f,
            });
            _combat.SetSpell(water);

            Assert.IsTrue(_combat.Attack());
            Assert.AreEqual(1, relay.ChannelStarts);
            Advance(1f);
            _combat.ReleaseAttack();

            Assert.AreEqual(1, relay.ChannelEnds);
            Assert.AreEqual(0, _target.Hits);
        }

        [Test]
        public void A_parry_that_raises_the_shield_is_reported()
        {
            var relay = new FakeRelay();
            _combat.Relay = relay;

            _combat.Parry();

            Assert.AreEqual(ActionStateId.Parry, _combat.Machine.Current);
            Assert.AreEqual(1, relay.Parries);
        }

        [Test]
        public void A_parry_with_no_charges_is_not_reported()
        {
            var relay = new FakeRelay();
            _combat.Relay = relay;
            for (var i = 0; i < 3; i++)
            {
                _combat.Parry();
                Advance(1f);
            }
            var before = relay.Parries;

            _combat.Parry();

            Assert.AreEqual(3, before);
            Assert.AreEqual(3, relay.Parries);
        }

        [Test]
        public void The_aim_the_relay_streams_comes_from_the_combat()
        {
            Assert.AreEqual(new Vector3(0f, 0f, 10f), _combat.AimTarget);
            Assert.AreEqual(1.3f, _combat.CastPoint.y, 1e-4f);
        }
    }
}

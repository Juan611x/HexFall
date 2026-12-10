using HexFall.Net;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The compact messages of the cast pipeline: how directions and charges are packed, how big each message
    // is on the wire, and that every message reads back what was written.
    public class NetCombatWireTests
    {
        private static int SizeOf<T>(T message) where T : struct, INetworkSerializable
        {
            using var writer = new FastBufferWriter(128, Allocator.Temp);
            writer.WriteNetworkSerializable(message);
            return writer.Length;
        }

        private static T RoundTrip<T>(T message) where T : struct, INetworkSerializable
        {
            using var writer = new FastBufferWriter(128, Allocator.Temp);
            writer.WriteNetworkSerializable(message);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out T read);
            return read;
        }

        [Test]
        public void A_packed_direction_reads_back_a_unit_vector_close_to_the_original()
        {
            var random = new System.Random(12345);
            for (var i = 0; i < 200; i++)
            {
                var v = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f).normalized;
                var back = PackedDirection.From(v).ToVector3();
                Assert.AreEqual(1f, back.magnitude, 0.001f, "a request direction must pass the server's unit check");
                Assert.Less((back - v).magnitude, 0.001f);
            }
        }

        [Test]
        public void An_axis_aligned_direction_survives_the_packing_exactly_enough()
        {
            Assert.Less((PackedDirection.From(Vector3.forward).ToVector3() - Vector3.forward).magnitude, 1e-3f);
            Assert.Less((PackedDirection.From(Vector3.down).ToVector3() - Vector3.down).magnitude, 1e-3f);
        }

        [Test]
        public void A_direction_that_is_not_finite_packs_to_the_zero_vector_the_server_refuses()
        {
            Assert.AreEqual(Vector3.zero, PackedDirection.From(new Vector3(float.NaN, 0f, 1f)).ToVector3());
            Assert.AreEqual(Vector3.zero, PackedDirection.From(Vector3.zero).ToVector3());
        }

        [Test]
        public void A_charge_is_packed_into_one_byte_and_clamped()
        {
            Assert.AreEqual(0f, CastWire.UnpackCharge(CastWire.PackCharge(0f)));
            Assert.AreEqual(1f, CastWire.UnpackCharge(CastWire.PackCharge(1f)));
            Assert.AreEqual(0.5f, CastWire.UnpackCharge(CastWire.PackCharge(0.5f)), 0.005f);
            Assert.AreEqual(1f, CastWire.UnpackCharge(CastWire.PackCharge(7f)));
            Assert.AreEqual(0f, CastWire.UnpackCharge(CastWire.PackCharge(-3f)));
            Assert.AreEqual(0f, CastWire.UnpackCharge(CastWire.PackCharge(float.NaN)));
        }

        [Test]
        public void Cast_ids_count_up_and_skip_zero_when_they_wrap()
        {
            Assert.AreEqual((ushort)1, CastWire.NextCastId(0));
            Assert.AreEqual((ushort)6, CastWire.NextCastId(5));
            Assert.AreEqual((ushort)1, CastWire.NextCastId(ushort.MaxValue));
        }

        [Test]
        public void The_cast_request_is_24_bytes_and_reads_back()
        {
            var message = new CastRequestMsg
            {
                CastId = 513, Spell = 3, Origin = new Vector3(1.5f, 2f, -3f), Direction = PackedDirection.From(Vector3.forward),
                Charge = CastWire.PackCharge(0.4f), ShotIndex = 2,
            };

            Assert.AreEqual(24, SizeOf(message));
            var read = RoundTrip(message);
            Assert.AreEqual(message.CastId, read.CastId);
            Assert.AreEqual(message.Spell, read.Spell);
            Assert.AreEqual(message.Origin, read.Origin);
            Assert.AreEqual(message.Direction.ToVector3(), read.Direction.ToVector3());
            Assert.AreEqual(message.Charge, read.Charge);
            Assert.AreEqual(message.ShotIndex, read.ShotIndex);
        }

        [Test]
        public void The_cast_broadcast_is_28_bytes_and_reads_back()
        {
            var message = new CastBroadcastMsg
            {
                CastId = 9, Spell = 2, Origin = new Vector3(4f, 5f, 6f), Direction = PackedDirection.From(Vector3.right),
                Charge = 200, ShotIndex = 1, Tick = 123456,
            };

            Assert.AreEqual(28, SizeOf(message));
            var read = RoundTrip(message);
            Assert.AreEqual(123456, read.Tick);
            Assert.AreEqual(message.Origin, read.Origin);
            Assert.AreEqual((byte)200, read.Charge);
        }

        [Test]
        public void The_channel_aim_is_20_bytes_and_reads_back()
        {
            var message = new ChannelAimMsg { CastId = 4, Origin = new Vector3(1f, 2f, 3f), Direction = PackedDirection.From(Vector3.up) };

            Assert.AreEqual(20, SizeOf(message));
            var read = RoundTrip(message);
            Assert.AreEqual((ushort)4, read.CastId);
            Assert.AreEqual(message.Origin, read.Origin);
        }

        [Test]
        public void The_hit_message_is_34_bytes_and_reads_back()
        {
            var message = new HitMsg
            {
                CastId = 11, ShotIndex = 2, Target = 42ul, Point = new Vector3(7f, 8f, 9f), Normal = PackedDirection.From(Vector3.back),
                Damage = 14, Result = (byte)HexFall.Player.ParryGrade.Partial, Spell = 9,
            };

            Assert.AreEqual(34, SizeOf(message));
            var read = RoundTrip(message);
            Assert.AreEqual((ushort)9, read.Spell);
            Assert.AreEqual((ushort)14, read.Damage);
            Assert.AreEqual((byte)HexFall.Player.ParryGrade.Partial, read.Result);
            Assert.AreEqual(42ul, read.Target);
            Assert.AreEqual(message.Point, read.Point);
            Assert.AreEqual((ushort)11, read.CastId);
        }

        [Test]
        public void The_vitals_state_is_7_bytes_and_reads_back_what_the_server_wrote()
        {
            var state = new HexFall.Player.Server.VitalsState(health: 64, maxHealth: 100, shieldCharges: 2, maxShieldCharges: 3, guarding: true);
            var wire = NetVitals.From(state);

            Assert.AreEqual(7, SizeOf(wire));
            var read = RoundTrip(wire).ToState();
            Assert.AreEqual(64, read.Health);
            Assert.AreEqual(100, read.MaxHealth);
            Assert.AreEqual(2, read.ShieldCharges);
            Assert.AreEqual(3, read.MaxShieldCharges);
            Assert.IsTrue(read.Guarding);
            Assert.IsTrue(read.Alive);
        }

        [Test]
        public void The_vitals_state_clamps_what_does_not_fit_and_an_untouched_one_is_unpublished()
        {
            var wire = NetVitals.From(new HexFall.Player.Server.VitalsState(-5, 70000, 999, 3, false));

            var read = wire.ToState();
            Assert.AreEqual(0, read.Health, "negative health is no health");
            Assert.AreEqual(ushort.MaxValue, read.MaxHealth);
            Assert.AreEqual(255, read.ShieldCharges);
            Assert.IsFalse(read.Alive);

            Assert.IsFalse(default(NetVitals).Published, "the default value is what a client sees before the server's first write");
            Assert.IsTrue(wire.Published);
        }

        [Test]
        public void The_rising_flag_travels_with_the_vitals_in_the_same_7_bytes_and_apart_from_the_guard()
        {
            var rising = new HexFall.Player.Server.VitalsState(100, 100, 3, 3, guarding: false, rising: true);
            var both = new HexFall.Player.Server.VitalsState(100, 100, 3, 3, guarding: true, rising: true);
            var guardOnly = new HexFall.Player.Server.VitalsState(100, 100, 3, 3, guarding: true);

            Assert.AreEqual(7, SizeOf(NetVitals.From(rising)));
            var readRising = RoundTrip(NetVitals.From(rising)).ToState();
            Assert.IsTrue(readRising.Rising);
            Assert.IsFalse(readRising.Guarding);
            var readBoth = RoundTrip(NetVitals.From(both)).ToState();
            Assert.IsTrue(readBoth.Rising);
            Assert.IsTrue(readBoth.Guarding);
            var readGuard = RoundTrip(NetVitals.From(guardOnly)).ToState();
            Assert.IsFalse(readGuard.Rising);
            Assert.IsTrue(readGuard.Guarding);
        }

        [Test]
        public void Rising_and_alive_share_one_value_so_a_copy_never_sees_one_without_the_other()
        {
            var revived = NetVitals.From(new HexFall.Player.Server.VitalsState(100, 100, 3, 3, false, rising: true));
            var done = NetVitals.From(new HexFall.Player.Server.VitalsState(100, 100, 3, 3, false, rising: false));

            Assert.IsFalse(revived.Equals(done), "the end of the window is a change that gets sent");
            var state = revived.ToState();
            Assert.IsTrue(state.Alive && state.Rising);
        }

        [Test]
        public void Two_equal_vitals_compare_equal_so_an_unchanged_state_is_not_sent_again()
        {
            var a = NetVitals.From(new HexFall.Player.Server.VitalsState(50, 100, 3, 3, false));
            var b = NetVitals.From(new HexFall.Player.Server.VitalsState(50, 100, 3, 3, false));
            var c = NetVitals.From(new HexFall.Player.Server.VitalsState(50, 100, 2, 3, false));

            Assert.IsTrue(a.Equals(b));
            Assert.IsFalse(a.Equals(c));
        }
    }
}

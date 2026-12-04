using Unity.Netcode;
using UnityEngine;

namespace HexFall.Net
{
    // A unit vector in three 16-bit components (6 bytes): the direction of a cast, the normal of an impact.
    // It reads back normalised, so a packed direction passes the server's unit-length check. A direction that
    // is not finite or is zero packs to zero, which the server refuses.
    public struct PackedDirection : INetworkSerializable
    {
        private const float Scale = 32767f;

        public short X;
        public short Y;
        public short Z;

        public static PackedDirection From(Vector3 direction)
        {
            var magnitude = direction.magnitude;
            if (float.IsNaN(magnitude) || float.IsInfinity(magnitude) || magnitude < 1e-6f) return default;
            var unit = direction / magnitude;
            return new PackedDirection { X = Pack(unit.x), Y = Pack(unit.y), Z = Pack(unit.z) };
        }

        public Vector3 ToVector3()
        {
            var v = new Vector3(X / Scale, Y / Scale, Z / Scale);
            return v.sqrMagnitude < 1e-6f ? Vector3.zero : v.normalized;
        }

        private static short Pack(float component) => (short)Mathf.RoundToInt(Mathf.Clamp(component, -1f, 1f) * Scale);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref X);
            serializer.SerializeValue(ref Y);
            serializer.SerializeValue(ref Z);
        }
    }

    // The small conversions of the cast messages.
    public static class CastWire
    {
        // Charge 0..1 as one byte (0..255); NaN and out-of-range values clamp.
        public static byte PackCharge(float charge)
        {
            if (float.IsNaN(charge)) return 0;
            return (byte)Mathf.RoundToInt(Mathf.Clamp01(charge) * 255f);
        }

        public static float UnpackCharge(byte packed) => packed / 255f;

        // Cast ids count up per player and wrap; 0 means "no cast", so it is skipped.
        public static ushort NextCastId(ushort current) => current == ushort.MaxValue ? (ushort)1 : (ushort)(current + 1);
    }

    // Owner -> server: one shot of a spell, or the start of a channel (the spell says which). 24 bytes.
    public struct CastRequestMsg : INetworkSerializable
    {
        public ushort CastId;
        public ushort Spell;
        public Vector3 Origin;
        public PackedDirection Direction;
        public byte Charge;
        public byte ShotIndex;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref CastId);
            serializer.SerializeValue(ref Spell);
            serializer.SerializeValue(ref Origin);
            serializer.SerializeNetworkSerializable(ref Direction);
            serializer.SerializeValue(ref Charge);
            serializer.SerializeValue(ref ShotIndex);
        }
    }

    // Server -> the other clients: an accepted cast, with the server tick it started on so a replica can join
    // the flight where it already is. The caster is the NetworkObject the message is sent on. 28 bytes.
    public struct CastBroadcastMsg : INetworkSerializable
    {
        public ushort CastId;
        public ushort Spell;
        public Vector3 Origin;
        public PackedDirection Direction;
        public byte Charge;
        public byte ShotIndex;
        public int Tick;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref CastId);
            serializer.SerializeValue(ref Spell);
            serializer.SerializeValue(ref Origin);
            serializer.SerializeNetworkSerializable(ref Direction);
            serializer.SerializeValue(ref Charge);
            serializer.SerializeValue(ref ShotIndex);
            serializer.SerializeValue(ref Tick);
        }
    }

    // The aim of a running channel, owner -> server -> the other clients. 20 bytes.
    public struct ChannelAimMsg : INetworkSerializable
    {
        public ushort CastId;
        public Vector3 Origin;
        public PackedDirection Direction;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref CastId);
            serializer.SerializeValue(ref Origin);
            serializer.SerializeNetworkSerializable(ref Direction);
        }
    }

    // Server -> every client: where one of a caster's casts struck. Target is the NetworkObjectId of the player
    // that was hit, or HitRecord.World. ShotIndex tells the shots of a burst apart. Damage is what the target took
    // after its shield and Result the shield's ParryGrade, so the victim can play its hit or parry feedback. Spell is the
    // SpellId of the cast (the hit shell takes its look from it). 34 bytes.
    public struct HitMsg : INetworkSerializable
    {
        public ushort CastId;
        public byte ShotIndex;
        public ulong Target;
        public Vector3 Point;
        public PackedDirection Normal;
        public ushort Damage;
        public byte Result;
        public ushort Spell;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref CastId);
            serializer.SerializeValue(ref ShotIndex);
            serializer.SerializeValue(ref Target);
            serializer.SerializeValue(ref Point);
            serializer.SerializeNetworkSerializable(ref Normal);
            serializer.SerializeValue(ref Damage);
            serializer.SerializeValue(ref Result);
            serializer.SerializeValue(ref Spell);
        }
    }
}

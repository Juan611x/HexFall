using System;
using HexFall.Player.Locomotion;
using Unity.Netcode;
using UnityEngine;

namespace HexFall.Net
{
    // Compact wire form of a LocomotionSnapshot. Values are quantized so that jitter below a step leaves
    // the network variable unchanged (no traffic), and clamped so a wild value cannot wrap.
    public struct NetLocomotion : INetworkSerializable, IEquatable<NetLocomotion>
    {
        public const float SpeedStep = 0.05f;
        public const float LandingStep = 0.1f;
        public const float HeightStep = 0.01f;

        private const byte GroundedFlag = 1;
        private const byte OverPhaseFlag = 2;
        private const byte OverDropFlag = 4;
        private const byte LandedOverFlag = 8;
        private const byte PublishedFlag = 16;

        public byte State;
        public byte Flags;
        public ushort Speed;
        public ushort Landing;
        public ushort Height;

        public static NetLocomotion From(LocomotionSnapshot snapshot)
        {
            byte flags = PublishedFlag;
            if (snapshot.Grounded) flags |= GroundedFlag;
            if (snapshot.ClimbOverPhase) flags |= OverPhaseFlag;
            if (snapshot.ClimbOverDrop) flags |= OverDropFlag;
            if (snapshot.LandedFromClimbOver) flags |= LandedOverFlag;
            return new NetLocomotion
            {
                State = (byte)snapshot.State,
                Flags = flags,
                Speed = Quantize(snapshot.PlanarSpeed, SpeedStep),
                Landing = Quantize(snapshot.LastLandingSpeed, LandingStep),
                Height = Quantize(snapshot.BodyHeight, HeightStep),
            };
        }

        // False until the owner's first publish: a network variable starts as default(NetLocomotion), which
        // would otherwise read as a zero-height, airborne body and be mirrored at spawn.
        public bool IsPublished => (Flags & PublishedFlag) != 0;

        // The state byte is written by the owner, so it is checked before it becomes a LocomotionStateId.
        // The states are the contiguous values 0..Climb (a test walks the enum to keep this in step); a range
        // check, since Enum.IsDefined boxes on every call and this runs on every network tick.
        public bool HasKnownState => State <= (byte)LocomotionStateId.Climb;

        public LocomotionSnapshot ToSnapshot() => new LocomotionSnapshot((LocomotionStateId)State, Speed * SpeedStep,
            (Flags & GroundedFlag) != 0, Landing * LandingStep, Height * HeightStep,
            (Flags & OverPhaseFlag) != 0, (Flags & OverDropFlag) != 0, (Flags & LandedOverFlag) != 0);

        private static ushort Quantize(float value, float step) =>
            (ushort)Mathf.RoundToInt(Mathf.Clamp(value / step, 0f, ushort.MaxValue));

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref State);
            serializer.SerializeValue(ref Flags);
            serializer.SerializeValue(ref Speed);
            serializer.SerializeValue(ref Landing);
            serializer.SerializeValue(ref Height);
        }

        public bool Equals(NetLocomotion other) => State == other.State && Flags == other.Flags
            && Speed == other.Speed && Landing == other.Landing && Height == other.Height;

        public override bool Equals(object obj) => obj is NetLocomotion other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(State, Flags, Speed, Landing, Height);
    }
}

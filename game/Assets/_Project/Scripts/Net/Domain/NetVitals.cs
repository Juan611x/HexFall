using System;
using HexFall.Player.Server;
using Unity.Netcode;

namespace HexFall.Net
{
    // The replicated vitals of one player, written by the server and read by everyone. 7 bytes, sent only when
    // something changes: health and its maximum (ushort), shield charges and their maximum (byte) and a flags
    // byte (bit 0: the guard is up, bit 1: rising from the respawn circle). Alive is health above zero. The default value (maximum 0) is what a client
    // sees before the server's first write, so it is not Published and must not be shown.
    public struct NetVitals : INetworkSerializable, IEquatable<NetVitals>
    {
        private const byte GuardingBit = 1;
        private const byte RisingBit = 2;

        public ushort Health;
        public ushort MaxHealth;
        public byte Charges;
        public byte MaxCharges;
        public byte Flags;

        public bool Published => MaxHealth > 0;

        public static NetVitals From(VitalsState state) => new NetVitals
        {
            Health = ClampUShort(state.Health),
            MaxHealth = ClampUShort(state.MaxHealth),
            Charges = ClampByte(state.ShieldCharges),
            MaxCharges = ClampByte(state.MaxShieldCharges),
            Flags = (byte)((state.Guarding ? GuardingBit : 0) | (state.Rising ? RisingBit : 0)),
        };

        public VitalsState ToState() =>
            new VitalsState(Health, MaxHealth, Charges, MaxCharges, (Flags & GuardingBit) != 0, (Flags & RisingBit) != 0);

        public bool Equals(NetVitals other) =>
            Health == other.Health && MaxHealth == other.MaxHealth && Charges == other.Charges
            && MaxCharges == other.MaxCharges && Flags == other.Flags;

        public override bool Equals(object obj) => obj is NetVitals other && Equals(other);

        public override int GetHashCode() => (Health << 16) ^ (MaxHealth << 8) ^ (Charges << 4) ^ MaxCharges ^ Flags;

        private static ushort ClampUShort(int value) => (ushort)(value < 0 ? 0 : value > ushort.MaxValue ? ushort.MaxValue : value);

        private static byte ClampByte(int value) => (byte)(value < 0 ? 0 : value > byte.MaxValue ? byte.MaxValue : value);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Health);
            serializer.SerializeValue(ref MaxHealth);
            serializer.SerializeValue(ref Charges);
            serializer.SerializeValue(ref MaxCharges);
            serializer.SerializeValue(ref Flags);
        }
    }
}

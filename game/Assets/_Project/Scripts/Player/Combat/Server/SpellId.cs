using System;

namespace HexFall.Player.Server
{
    // The compact wire id of a spell. 0 is "no spell"; registered spells start at 1.
    public readonly struct SpellId : IEquatable<SpellId>
    {
        public static readonly SpellId None = new SpellId(0);

        public readonly ushort Value;

        public SpellId(ushort value) => Value = value;

        public bool IsValid => Value != 0;

        public bool Equals(SpellId other) => Value == other.Value;

        public override bool Equals(object obj) => obj is SpellId other && Equals(other);

        public override int GetHashCode() => Value;

        public override string ToString() => $"SpellId({Value})";

        public static bool operator ==(SpellId a, SpellId b) => a.Value == b.Value;

        public static bool operator !=(SpellId a, SpellId b) => a.Value != b.Value;
    }
}

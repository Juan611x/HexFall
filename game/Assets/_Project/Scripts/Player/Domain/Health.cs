namespace HexFall.Player
{
    public sealed class Health
    {
        // floor: the lowest health damage can leave (kept within 0..max). Above 0 the owner can not die, e.g. in the
        // tutorial. The default 0 is ordinary health.
        public Health(int max, int floor = 0)
        {
            Max = max;
            Current = max;
            Floor = floor < 0 ? 0 : floor > max ? max : floor;
        }

        public int Max { get; }
        public int Floor { get; }
        public int Current { get; private set; }
        public bool IsDead => Current <= 0;

        // Returns the damage actually applied (never more than the health left above the floor).
        public int TakeDamage(int amount)
        {
            if (amount <= 0) return 0;
            var room = Current > Floor ? Current - Floor : 0;
            var applied = amount > room ? room : amount;
            Current -= applied;
            return applied;
        }

        // Like TakeDamage, but never leaves less than 1 health (or the floor, if higher). Returns what was applied.
        public int TakeNonLethal(int amount)
        {
            if (amount <= 0) return 0;
            var lowest = Floor > 1 ? Floor : 1;
            var room = Current > lowest ? Current - lowest : 0;
            return TakeDamage(amount > room ? room : amount);
        }

        // Returns the health actually restored (never above max). The dead are not revived.
        public int Heal(int amount)
        {
            if (amount <= 0 || IsDead) return 0;
            var applied = amount > Max - Current ? Max - Current : amount;
            Current += applied;
            return applied;
        }

        public void Reset() => Current = Max;
    }
}

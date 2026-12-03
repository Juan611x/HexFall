namespace HexFall.Player.Server
{
    // The picture of one combatant that every client needs: health, shield charges and whether the guard is up.
    // The server derives it from a ServerCombatant at a server time; the net layer ships it and the owner's
    // PlayerVitals shows it. Pure: no Netcode here.
    public readonly struct VitalsState
    {
        public readonly int Health;
        public readonly int MaxHealth;
        public readonly int ShieldCharges;
        public readonly int MaxShieldCharges;
        public readonly bool Guarding;

        public VitalsState(int health, int maxHealth, int shieldCharges, int maxShieldCharges, bool guarding)
        {
            Health = health;
            MaxHealth = maxHealth;
            ShieldCharges = shieldCharges;
            MaxShieldCharges = maxShieldCharges;
            Guarding = guarding;
        }

        public bool Alive => Health > 0;

        public static VitalsState From(ServerCombatant combatant, float now) =>
            new VitalsState(combatant.Health.Current, combatant.Health.Max, combatant.ShieldCharges(now),
                combatant.MaxShieldCharges, combatant.IsGuarding(now));
    }
}

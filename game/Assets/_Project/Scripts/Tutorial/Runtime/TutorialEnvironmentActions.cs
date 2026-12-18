using System;
using System.Globalization;
using HexFall.Player;

namespace HexFall.Tutorial.Runtime
{
    // The verbs a tutorial step can run when it starts: show:<group>, hide:<group>, damage_player:<hp>, drain_shield.
    public static class TutorialEnvironmentActions
    {
        public const string ShowVerb = "show";
        public const string HideVerb = "hide";
        public const string DamagePlayerVerb = "damage_player";
        public const string DrainShieldVerb = "drain_shield";

        // Failures are thrown into the dispatcher, which reports them through its warning callback.
        public static void Register(TutorialActionDispatcher dispatcher, TutorialGroupSet groups, PlayerVitals vitals,
            PlayerCombat combat)
        {
            if (dispatcher == null) throw new ArgumentNullException(nameof(dispatcher));
            if (groups == null) throw new ArgumentNullException(nameof(groups));

            dispatcher.Register(ShowVerb, id => SetShown(groups, id, true));
            dispatcher.Register(HideVerb, id => SetShown(groups, id, false));
            dispatcher.Register(DamagePlayerVerb, amount =>
            {
                if (vitals == null) throw new InvalidOperationException("the player has no PlayerVitals");
                if (!int.TryParse(amount, NumberStyles.Integer, CultureInfo.InvariantCulture, out var hp) || hp <= 0)
                    throw new ArgumentException("'" + amount + "' is not a positive health amount");
                vitals.TakeUnblockableDamage(hp);
            });
            dispatcher.Register(DrainShieldVerb, _ =>
            {
                if (combat == null) throw new InvalidOperationException("the player has no PlayerCombat");
                combat.DrainShield();
            });
        }

        private static void SetShown(TutorialGroupSet groups, string id, bool shown)
        {
            if (!groups.SetShown(id, shown)) throw new ArgumentException("no tutorial group '" + id + "'");
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace HexFall.Player
{
    // Hands out wizard colors so that no two players in a match share one.
    public sealed class WizardColorAssigner
    {
        public static readonly int MaxPlayers = Enum.GetValues(typeof(WizardColor)).Length;

        private readonly Random _random;

        public WizardColorAssigner(Random random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        // Returns playerCount distinct colors in random order.
        public WizardColor[] AssignMatch(int playerCount)
        {
            if (playerCount < 0 || playerCount > MaxPlayers)
                throw new ArgumentOutOfRangeException(nameof(playerCount), playerCount,
                    $"A match holds between 0 and {MaxPlayers} players.");

            var pool = Shuffle(AllColors());
            return pool.Take(playerCount).ToArray();
        }

        // Picks a random color nobody holds yet. Returns false when every color is taken.
        public bool TryAssignLateJoiner(IEnumerable<WizardColor> taken, out WizardColor color)
        {
            var free = AllColors().Except(taken ?? Enumerable.Empty<WizardColor>()).ToList();
            if (free.Count == 0)
            {
                color = default;
                return false;
            }

            color = free[_random.Next(free.Count)];
            return true;
        }

        private static List<WizardColor> AllColors() => Enum.GetValues(typeof(WizardColor)).Cast<WizardColor>().ToList();

        // Fisher-Yates.
        private List<WizardColor> Shuffle(List<WizardColor> items)
        {
            for (var i = items.Count - 1; i > 0; i--)
            {
                var j = _random.Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }

            return items;
        }
    }
}

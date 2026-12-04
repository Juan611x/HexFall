using System;
using System.Collections.Generic;
using HexFall.Player.Spells;

namespace HexFall.Player.Server
{
    // The table that turns a SpellDefinition into a SpellId and back. The server and every client build it
    // from the same spells, so the ids agree: the base spell is id 1 and the rest follow in ordinal name
    // order, whatever order they are listed in. Names must be unique for that reason.
    public sealed class SpellRegistry
    {
        private readonly SpellDefinition[] _spells;
        private readonly Dictionary<SpellDefinition, SpellId> _ids = new Dictionary<SpellDefinition, SpellId>();

        public SpellRegistry(SpellDefinition baseSpell, IEnumerable<SpellDefinition> others)
        {
            if (baseSpell == null) throw new ArgumentNullException(nameof(baseSpell));
            var rest = new List<SpellDefinition>();
            var names = new HashSet<string> { baseSpell.name };
            if (others != null)
            {
                foreach (var spell in others)
                {
                    if (spell == null) throw new ArgumentException("A spell in the list is missing.", nameof(others));
                    if (ReferenceEquals(spell, baseSpell) || rest.Contains(spell)) continue;
                    if (!names.Add(spell.name))
                        throw new ArgumentException($"Two spells share the name '{spell.name}'.", nameof(others));
                    rest.Add(spell);
                }
            }
            rest.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            if (rest.Count + 1 > ushort.MaxValue) throw new ArgumentException("Too many spells for a ushort id.", nameof(others));

            _spells = new SpellDefinition[rest.Count + 1];
            _spells[0] = baseSpell;
            for (var i = 0; i < rest.Count; i++) _spells[i + 1] = rest[i];
            for (var i = 0; i < _spells.Length; i++) _ids[_spells[i]] = new SpellId((ushort)(i + 1));
        }

        public int Count => _spells.Length;

        public SpellDefinition Base => _spells[0];

        public SpellId BaseId => new SpellId(1);

        // None for a spell that is not registered (or null).
        public SpellId IdOf(SpellDefinition spell) =>
            spell != null && _ids.TryGetValue(spell, out var id) ? id : SpellId.None;

        public bool TryGet(SpellId id, out SpellDefinition spell)
        {
            if (id.Value == 0 || id.Value > _spells.Length)
            {
                spell = null;
                return false;
            }
            spell = _spells[id.Value - 1];
            return true;
        }
    }
}

using System;
using System.Collections.Generic;
using HexFall.Player.Spells;
using UnityEngine;

namespace HexFall.Player.Server
{
    // The list the server and every client build their SpellRegistry from, so a SpellId means the same spell
    // on every machine. It lists the base spell and every other spell of the project; a test checks that no
    // SpellDefinition asset is missing. Ids come from the registry (base = 1, the rest in ordinal name order),
    // not from the order of this list.
    [CreateAssetMenu(menuName = "HexFall/Spell Registry", fileName = "SpellRegistry")]
    public sealed class SpellRegistryAsset : ScriptableObject
    {
        [SerializeField] private SpellDefinition baseSpell;
        [SerializeField] private SpellDefinition[] spells = Array.Empty<SpellDefinition>();

        private SpellRegistry _built;

        public SpellDefinition BaseSpell => baseSpell;

        public IReadOnlyList<SpellDefinition> Spells => spells;

        // The registry of this list, built once.
        public SpellRegistry Build() => _built ??= new SpellRegistry(baseSpell, spells);

        // Replaces the list (editor setup and tests).
        public void Configure(SpellDefinition newBase, IEnumerable<SpellDefinition> others)
        {
            baseSpell = newBase;
            spells = new List<SpellDefinition>(others ?? Array.Empty<SpellDefinition>()).ToArray();
            _built = null;
        }

        private void OnValidate() => _built = null;
    }
}

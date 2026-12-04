using System.Collections.Generic;
using HexFall.Player.Server;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The asset both the server and every client build their SpellRegistry from: it must list the base spell
    // and every spell asset of the project, or an id would mean different spells on different machines.
    public class SpellRegistryAssetTests
    {
        private const string AssetPath = "Assets/_Project/Spells/SpellRegistry.asset";

        private static SpellRegistryAsset Load() => AssetDatabase.LoadAssetAtPath<SpellRegistryAsset>(AssetPath);

        private static List<SpellDefinition> AllSpellAssets()
        {
            var all = new List<SpellDefinition>();
            foreach (var guid in AssetDatabase.FindAssets("t:SpellDefinition"))
                all.Add(AssetDatabase.LoadAssetAtPath<SpellDefinition>(AssetDatabase.GUIDToAssetPath(guid)));
            return all;
        }

        [Test]
        public void The_registry_asset_exists()
        {
            Assert.IsNotNull(Load(), AssetPath);
        }

        [Test]
        public void The_registry_lists_every_spell_definition_asset_of_the_project()
        {
            var registry = Load().Build();
            var spells = AllSpellAssets();

            Assert.Greater(spells.Count, 0);
            foreach (var spell in spells)
                Assert.IsTrue(registry.IdOf(spell).IsValid, $"{spell.name} is not in the SpellRegistry asset");
            Assert.AreEqual(spells.Count, registry.Count, "the registry lists nothing that is not a spell asset");
        }

        [Test]
        public void The_base_spell_is_Spell_Base_with_id_one()
        {
            var asset = Load();
            var registry = asset.Build();

            Assert.AreEqual("Spell_Base", registry.Base.name);
            Assert.AreEqual(1, registry.IdOf(registry.Base).Value);
            Assert.AreSame(asset.BaseSpell, registry.Base);
        }

        [Test]
        public void Two_builds_agree_on_every_id()
        {
            var a = Load().Build();
            var b = Load().Build();
            foreach (var spell in AllSpellAssets()) Assert.AreEqual(a.IdOf(spell), b.IdOf(spell));
        }

        [Test]
        public void The_ids_follow_the_ordinal_name_order_after_the_base_spell()
        {
            var registry = Load().Build();
            var names = new List<string>();
            for (ushort id = 1; registry.TryGet(new SpellId(id), out var spell); id++) names.Add(spell.name);

            Assert.AreEqual("Spell_Base", names[0]);
            var rest = names.GetRange(1, names.Count - 1);
            var sorted = new List<string>(rest);
            sorted.Sort(string.CompareOrdinal);
            CollectionAssert.AreEqual(sorted, rest);
        }
    }
}

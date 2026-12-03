using HexFall.Player.Server;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // The compact wire id of a spell: the server and every client build the same table from the same spells.
    public class SpellRegistryTests
    {
        private static SpellDefinition Spell(string name)
        {
            var s = ScriptableObject.CreateInstance<SpellDefinition>();
            s.name = name;
            return s;
        }

        [Test]
        public void The_base_spell_has_the_first_id_and_the_others_follow_in_name_order()
        {
            var bolt = Spell("Base");
            var water = Spell("Water");
            var fire = Spell("Fire");
            var registry = new SpellRegistry(bolt, new[] { water, fire });

            Assert.AreEqual(new SpellId(1), registry.BaseId);
            Assert.AreEqual(new SpellId(1), registry.IdOf(bolt));
            Assert.AreEqual(new SpellId(2), registry.IdOf(fire));
            Assert.AreEqual(new SpellId(3), registry.IdOf(water));
            Assert.AreEqual(3, registry.Count);
        }

        [Test]
        public void The_order_does_not_depend_on_the_order_the_spells_are_given_in()
        {
            var bolt = Spell("Base");
            var air = Spell("Air");
            var earth = Spell("Earth");
            var fire = Spell("Fire");
            var a = new SpellRegistry(bolt, new[] { earth, air, fire });
            var b = new SpellRegistry(bolt, new[] { fire, earth, air });
            foreach (var spell in new[] { air, earth, fire })
                Assert.AreEqual(a.IdOf(spell), b.IdOf(spell), spell.name);
            Assert.AreEqual(new SpellId(2), a.IdOf(air));
        }

        [Test]
        public void An_id_maps_back_to_its_spell()
        {
            var bolt = Spell("Base");
            var fire = Spell("Fire");
            var registry = new SpellRegistry(bolt, new[] { fire });

            Assert.IsTrue(registry.TryGet(registry.IdOf(fire), out var found));
            Assert.AreSame(fire, found);
            Assert.IsTrue(registry.TryGet(registry.BaseId, out found));
            Assert.AreSame(bolt, found);
        }

        [Test]
        public void Unknown_ids_and_spells_do_not_resolve()
        {
            var registry = new SpellRegistry(Spell("Base"), new[] { Spell("Fire") });

            Assert.IsFalse(registry.TryGet(SpellId.None, out var none));
            Assert.IsNull(none);
            Assert.IsFalse(registry.TryGet(new SpellId(3), out _));
            Assert.IsFalse(registry.TryGet(new SpellId(ushort.MaxValue), out _));
            Assert.AreEqual(SpellId.None, registry.IdOf(Spell("Stranger")));
            Assert.AreEqual(SpellId.None, registry.IdOf(null));
            Assert.IsFalse(SpellId.None.IsValid);
        }

        [Test]
        public void A_duplicate_name_or_a_missing_spell_is_rejected()
        {
            Assert.Throws<System.ArgumentException>(() => new SpellRegistry(Spell("Base"), new[] { Spell("Fire"), Spell("Fire") }));
            Assert.Throws<System.ArgumentException>(() => new SpellRegistry(Spell("Base"), new SpellDefinition[] { null }));
            Assert.Throws<System.ArgumentNullException>(() => new SpellRegistry(null, new SpellDefinition[0]));
        }

        [Test]
        public void The_same_spell_listed_twice_is_registered_once()
        {
            var bolt = Spell("Base");
            var fire = Spell("Fire");
            var registry = new SpellRegistry(bolt, new[] { bolt, fire, fire });
            Assert.AreEqual(2, registry.Count);
        }
    }
}

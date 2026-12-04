using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using HexFall.Player.Server;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // The seams a networked match uses to take over the pickups: a pickup hands touches to an authority (the
    // server) instead of applying itself, shows the availability the server reports, and a wizard's Interact is
    // relayed instead of swapping locally. Offline (no authority, no relay) nothing changes.
    public class NetworkPickupSeamTests
    {
        private readonly List<Object> _made = new List<Object>();

        private sealed class FakeAuthority : IPickupAuthority
        {
            public bool Governs { get; set; } = true;
            public readonly List<(Pickup Pickup, GameObject Collector)> Touches = new List<(Pickup, GameObject)>();
            public void Touched(Pickup pickup, GameObject collector) => Touches.Add((pickup, collector));
        }

        private sealed class FakeRelay : ISpellInteractRelay
        {
            public bool Relaying { get; set; } = true;
            public readonly List<SpellPickup> Asked = new List<SpellPickup>();
            public void InteractWith(SpellPickup pickup) => Asked.Add(pickup);
        }

        private T Track<T>(T o) where T : Object
        {
            _made.Add(o);
            return o;
        }

        private static void Set(object target, string field, object value)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var found = type.GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                if (found == null) continue;
                found.SetValue(target, value);
                return;
            }
            Assert.Fail("no field " + field);
        }

        private static void Call(Component c, string method)
        {
            for (var type = c.GetType(); type != null; type = type.BaseType)
            {
                var found = type.GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (found == null) continue;
                found.Invoke(c, null);
                return;
            }
            Assert.Fail("no method " + method);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private HealthPotionPickup NewPotion(out GameObject visual)
        {
            var go = Track(new GameObject("Potion"));
            go.AddComponent<SphereCollider>();
            var potion = go.AddComponent<HealthPotionPickup>();
            visual = Track(new GameObject("Visual"));
            visual.transform.SetParent(go.transform, false);
            Set(potion, "visual", visual.transform);
            Call(potion, "Awake");
            return potion;
        }

        private SpellPickup NewSpellPickup(SpellDefinition spell)
        {
            var go = Track(new GameObject("SpellPickup"));
            go.AddComponent<SphereCollider>();
            var pickup = go.AddComponent<SpellPickup>();
            Set(pickup, "spell", spell);
            Call(pickup, "Awake");
            return pickup;
        }

        private SpellDefinition NewSpell(string name)
        {
            var spell = Track(ScriptableObject.CreateInstance<SpellDefinition>());
            spell.name = name;
            return spell;
        }

        // ---- Pickup ----

        [Test]
        public void A_pickup_exposes_what_the_server_needs_to_know_about_it()
        {
            var potion = NewPotion(out _);
            Set(potion, "healAmount", 35);

            Assert.AreEqual(PickupKind.Heal, potion.Kind);
            Assert.AreEqual(35, potion.Amount);
            Assert.AreEqual(15f, potion.RespawnSeconds);
        }

        [Test]
        public void A_governed_pickup_hands_a_touch_to_the_authority_and_does_nothing_itself()
        {
            var potion = NewPotion(out var visual);
            var authority = new FakeAuthority();
            potion.Authority = authority;
            var collector = Track(new GameObject("Collector"));

            var collected = potion.TryCollect(collector);

            Assert.IsFalse(collected, "the server decides, not the pickup");
            Assert.AreEqual(1, authority.Touches.Count);
            Assert.AreSame(potion, authority.Touches[0].Pickup);
            Assert.AreSame(collector, authority.Touches[0].Collector);
            Assert.IsTrue(visual.activeSelf, "it stays until the server says it is gone");
        }

        [Test]
        public void An_authority_that_does_not_govern_leaves_the_pickup_offline()
        {
            var potion = NewPotion(out _);
            var authority = new FakeAuthority { Governs = false };
            potion.Authority = authority;

            potion.TryCollect(Track(new GameObject("Collector")));

            Assert.AreEqual(0, authority.Touches.Count);
        }

        [Test]
        public void The_server_taking_a_pickup_hides_it_and_its_return_shows_it_again()
        {
            var potion = NewPotion(out var visual);
            potion.Authority = new FakeAuthority();

            potion.ShowAvailability(false, false);
            Assert.IsFalse(visual.activeSelf);
            Assert.IsFalse(potion.IsShown);

            potion.ShowAvailability(true, false);
            Assert.IsTrue(visual.activeSelf);
            Assert.IsTrue(potion.IsShown);
        }

        [Test]
        public void A_governed_pickup_does_not_come_back_on_its_own()
        {
            var potion = NewPotion(out var visual);
            potion.Authority = new FakeAuthority();
            potion.ShowAvailability(false, false);

            Call(potion, "Update");

            Assert.IsFalse(visual.activeSelf, "only the server's word brings it back");
        }

        // ---- SpellPickup ----

        [Test]
        public void A_spell_pickup_taken_by_the_server_is_hidden_and_out_of_reach_until_it_is_back()
        {
            var pickup = NewSpellPickup(NewSpell("Fire"));

            pickup.SetAvailable(false);
            Assert.IsTrue(pickup.Consumed);
            Assert.IsFalse(pickup.gameObject.activeSelf);

            pickup.SetAvailable(true);
            Assert.IsFalse(pickup.Consumed);
            Assert.IsTrue(pickup.gameObject.activeSelf);
        }

        [Test]
        public void A_spell_pickup_has_a_respawn_time()
        {
            Assert.AreEqual(20f, NewSpellPickup(NewSpell("Fire")).RespawnSeconds);
        }

        // ---- SpellInteractor ----

        private SpellInteractor NewWizard(SpellDefinition held, out PlayerCombat combat)
        {
            var go = Track(new GameObject("Wizard"));
            combat = go.AddComponent<PlayerCombat>();
            Set(combat, "activeSpell", held);
            Call(combat, "Awake");
            var interactor = go.AddComponent<SpellInteractor>();
            Call(interactor, "Awake");
            return interactor;
        }

        [Test]
        public void A_relayed_interact_asks_the_server_and_swaps_nothing_locally()
        {
            var baseSpell = NewSpell("Base");
            var interactor = NewWizard(baseSpell, out var combat);
            var relay = new FakeRelay();
            interactor.Relay = relay;
            var pickup = NewSpellPickup(NewSpell("Fire"));
            interactor.Reach(pickup);

            var done = interactor.Interact();

            Assert.IsTrue(done);
            CollectionAssert.AreEqual(new[] { pickup }, relay.Asked);
            Assert.AreSame(baseSpell, combat.ActiveSpell, "the held spell comes from the server");
            Assert.AreEqual("Fire", pickup.Spell.name, "and the pickup keeps what it holds");
        }

        [Test]
        public void A_relayed_interact_with_nothing_in_reach_asks_nothing()
        {
            var interactor = NewWizard(NewSpell("Base"), out _);
            var relay = new FakeRelay();
            interactor.Relay = relay;

            Assert.IsFalse(interactor.Interact());
            Assert.AreEqual(0, relay.Asked.Count);
        }

        [Test]
        public void A_relay_that_is_not_relaying_leaves_the_swap_offline()
        {
            var fire = NewSpell("Fire");
            var interactor = NewWizard(NewSpell("Base"), out var combat);
            var relay = new FakeRelay { Relaying = false };
            interactor.Relay = relay;
            interactor.Reach(NewSpellPickup(fire));

            Assert.IsTrue(interactor.Interact());

            Assert.AreSame(fire, combat.ActiveSpell);
            Assert.AreEqual(0, relay.Asked.Count);
        }
    }
}

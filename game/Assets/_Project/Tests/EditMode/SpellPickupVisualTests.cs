using System.Reflection;
using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // A spell pickup shows the held spell's own visual under its floating model (so bob and spin carry it),
    // swaps it when Interact swaps the spell, and keeps the tinted sphere for spells that have none.
    public class SpellPickupVisualTests
    {
        private readonly System.Collections.Generic.List<Object> _made = new System.Collections.Generic.List<Object>();

        private T Track<T>(T o) where T : Object
        {
            _made.Add(o);
            return o;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(target, value);

        private SpellDefinition NewSpell(string name, Color color, GameObject visual)
        {
            var spell = Track(ScriptableObject.CreateInstance<SpellDefinition>());
            spell.name = name;
            Set(spell, "color", color);
            Set(spell, "pickupVisual", visual);
            return spell;
        }

        private GameObject NewVisualPrefab(string name)
        {
            var go = Track(new GameObject(name));
            go.SetActive(false); // a stand-in prefab: never part of the scene itself
            return go;
        }

        private SpellPickup NewPickup(SpellDefinition spell)
        {
            var go = Track(new GameObject("Pickup"));
            go.AddComponent<SphereCollider>();
            var pickup = go.AddComponent<SpellPickup>();
            var visual = Track(GameObject.CreatePrimitive(PrimitiveType.Sphere));
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.transform.SetParent(go.transform, false);
            Set(pickup, "visual", visual.transform);
            Set(pickup, "tint", visual.GetComponent<Renderer>());
            Set(pickup, "spell", spell);
            typeof(SpellPickup).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(pickup, null);
            return pickup;
        }

        private static Transform VisualOf(SpellPickup p) =>
            (Transform)typeof(SpellPickup).GetField("visual", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(p);

        private static Renderer TintOf(SpellPickup p) =>
            (Renderer)typeof(SpellPickup).GetField("tint", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(p);

        [Test]
        public void SpellDefinitionExposesItsPickupVisual()
        {
            var prefab = NewVisualPrefab("Orb");
            Assert.AreSame(prefab, NewSpell("Fire", Color.red, prefab).PickupVisual);
            Assert.IsNull(NewSpell("Plain", Color.white, null).PickupVisual);
        }

        [Test]
        public void ASpellWithAVisualShowsItAsAChildOfTheFloatingModel()
        {
            var pickup = NewPickup(NewSpell("Fire", Color.red, NewVisualPrefab("Orb")));

            var shown = pickup.ShownVisual;
            Assert.IsNotNull(shown);
            Assert.AreSame(VisualOf(pickup), shown.transform.parent);
            Assert.AreEqual(Vector3.zero, shown.transform.localPosition);
            Assert.IsTrue(shown.activeSelf);
            Assert.IsFalse(TintOf(pickup).enabled, "the fallback sphere is hidden while a custom visual shows");
        }

        [Test]
        public void HoldingAnotherSpellReplacesTheShownVisual()
        {
            var pickup = NewPickup(NewSpell("Fire", Color.red, NewVisualPrefab("Orb")));
            var old = pickup.ShownVisual;

            pickup.Hold(NewSpell("Water", Color.blue, NewVisualPrefab("Drop")));

            Assert.IsTrue(old == null, "the previous visual is gone");
            Assert.IsNotNull(pickup.ShownVisual);
            StringAssert.StartsWith("Drop", pickup.ShownVisual.name);
            Assert.AreEqual(1, VisualOf(pickup).childCount);
        }

        [Test]
        public void ASpellWithoutAVisualShowsTheTintedSphere()
        {
            var pickup = NewPickup(NewSpell("Plain", Color.green, null));

            Assert.IsNull(pickup.ShownVisual);
            Assert.IsTrue(TintOf(pickup).enabled);
            var block = new MaterialPropertyBlock();
            TintOf(pickup).GetPropertyBlock(block);
            Assert.AreEqual(Color.green, block.GetColor("_BaseColor"));
        }

        [Test]
        public void HoldingASpellWithoutAVisualRestoresAndTintsTheSphere()
        {
            var pickup = NewPickup(NewSpell("Fire", Color.red, NewVisualPrefab("Orb")));

            pickup.Hold(NewSpell("Plain", Color.yellow, null));

            Assert.IsNull(pickup.ShownVisual);
            Assert.AreEqual(0, VisualOf(pickup).childCount);
            Assert.IsTrue(TintOf(pickup).enabled);
            var block = new MaterialPropertyBlock();
            TintOf(pickup).GetPropertyBlock(block);
            Assert.AreEqual(Color.yellow, block.GetColor("_BaseColor"));
        }

        [Test]
        public void HoldingTheSameSpellKeepsASingleVisual()
        {
            var spell = NewSpell("Fire", Color.red, NewVisualPrefab("Orb"));
            var pickup = NewPickup(spell);

            pickup.Hold(spell);

            Assert.AreEqual(1, VisualOf(pickup).childCount);
        }

        [Test]
        public void ANullSpellShowsNothingAndDoesNotThrow()
        {
            var pickup = NewPickup(NewSpell("Fire", Color.red, NewVisualPrefab("Orb")));

            Assert.DoesNotThrow(() => pickup.Hold(null));

            Assert.IsNull(pickup.ShownVisual);
            Assert.AreEqual(0, VisualOf(pickup).childCount);
            Assert.IsTrue(TintOf(pickup).enabled);
        }

        [Test]
        public void ConsumingStillDisablesThePickup()
        {
            var pickup = NewPickup(NewSpell("Fire", Color.red, NewVisualPrefab("Orb")));

            pickup.Consume();

            Assert.IsTrue(pickup.Consumed);
            Assert.IsFalse(pickup.gameObject.activeSelf);
        }
    }
}

using System.Collections.Generic;
using System.Reflection;
using HexFall.Player;
using HexFall.Player.Spells;
using HexFall.UI;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // What a struck wizard shows: the hit shell and a damage number, the way the training dummy does, from the
    // damage the server says it took. A hit the shield absorbed completely shows neither (the shield pulses).
    public class HitFeedbackTests
    {
        private readonly List<Object> _made = new List<Object>();
        private GameObject _root;
        private HitFeedback _feedback;
        private HitShell _shell;
        private SpellDefinition _spell;
        private readonly List<(Vector3 At, int Amount)> _popups = new List<(Vector3, int)>();

        private void Collect(Vector3 at, int amount) => _popups.Add((at, amount));

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Struck");
            _made.Add(_root);
            var body = new GameObject("Body");
            body.transform.SetParent(_root.transform, false);
            var mesh = new Mesh();
            mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
            mesh.triangles = new[] { 0, 1, 2 };
            _made.Add(mesh);
            body.AddComponent<MeshFilter>().sharedMesh = mesh;
            body.AddComponent<MeshRenderer>();
            _shell = _root.AddComponent<HitShell>();
            _feedback = _root.AddComponent<HitFeedback>();

            _spell = ScriptableObject.CreateInstance<SpellDefinition>();
            _made.Add(_spell);
            var material = new Material(Shader.Find("Hidden/InternalErrorShader"));
            _made.Add(material);
            typeof(SpellDefinition).GetField("effects", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(_spell, new SpellDefinition.SpellEffects { hitShellMaterial = material });
            DamageFeed.Dealt += Collect;
        }

        [TearDown]
        public void TearDown()
        {
            DamageFeed.Dealt -= Collect;
            _popups.Clear();
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        [Test]
        public void A_hit_that_took_damage_plays_the_shell_and_shows_the_damage_at_the_hit_point()
        {
            var point = new Vector3(1f, 2f, 3f);

            _feedback.Show(new HitInfo(14, null, point, Vector3.up, _spell), 14);

            Assert.AreEqual(1, _shell.ActiveSlots);
            Assert.AreEqual(1, _popups.Count);
            Assert.AreEqual(point, _popups[0].At);
            Assert.AreEqual(14, _popups[0].Amount);
        }

        [Test]
        public void A_partly_absorbed_hit_shows_only_the_damage_that_got_through()
        {
            _feedback.Show(new HitInfo(20, null, Vector3.zero, Vector3.up, _spell), 7);

            Assert.AreEqual(7, _popups[0].Amount);
            Assert.AreEqual(1, _shell.ActiveSlots);
        }

        [Test]
        public void A_fully_absorbed_hit_shows_neither_shell_nor_number()
        {
            _feedback.Show(new HitInfo(20, null, Vector3.zero, Vector3.up, _spell), 0);

            Assert.AreEqual(0, _shell.ActiveSlots);
            Assert.IsEmpty(_popups);
        }

        [Test]
        public void A_blocked_hit_plays_the_shield_shell_and_not_the_body_shell()
        {
            var sphere = new GameObject("Shield");
            _made.Add(sphere);
            sphere.transform.SetParent(_root.transform, false);
            var mesh = new Mesh();
            mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
            mesh.triangles = new[] { 0, 1, 2 };
            _made.Add(mesh);
            sphere.AddComponent<MeshFilter>().sharedMesh = mesh;
            sphere.AddComponent<MeshRenderer>().enabled = false;
            sphere.AddComponent<MagicShield>();
            var shieldShell = sphere.AddComponent<HitShell>();
            typeof(HitShell).GetField("target", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(shieldShell, HitShell.ShellTarget.Shield);

            _feedback.ShowShield(new HitInfo(20, null, Vector3.zero, Vector3.up, _spell));

            Assert.AreEqual(1, shieldShell.ActiveSlots);
            Assert.AreEqual(0, _shell.ActiveSlots);
            Assert.IsEmpty(_popups, "the shield's pulse is the feedback, no damage number");
        }

        [Test]
        public void A_blocked_hit_on_a_wizard_without_a_shield_shell_does_nothing()
        {
            Assert.DoesNotThrow(() => _feedback.ShowShield(new HitInfo(20, null, Vector3.zero, Vector3.up, _spell)));
            Assert.AreEqual(0, _shell.ActiveSlots);
        }
    }
}

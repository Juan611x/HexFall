using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // The hit shell adapter: mirrors the target's own renderers into pooled shell renderers, one shell per hit, and
    // drives them from HitShellTimeline through a MaterialPropertyBlock.
    public class HitShellTests
    {
        private const string FirePath = "Assets/_Project/Spells/Spell_Fire.asset";
        private const string MaterialPath = "Assets/_Project/VFX/HitShell/Materials/M_HitShell_Fire.mat";
        private const string DummyPath = "Assets/_Project/Prefabs/Combat/TrainingDummy.prefab";
        private const string ShooterDummyPath = "Assets/_Project/Prefabs/Combat/TrainingDummy_Shooter.prefab";

        private readonly List<Object> _made = new List<Object>();
        private GameObject _root;
        private HitShell _shell;
        private SkinnedMeshRenderer _skinned;
        private MeshRenderer _static;
        private Transform _boneA;
        private Transform _boneB;
        private Mesh _skinMesh;
        private Mesh _staticMesh;
        private Material _material;

        private T Track<T>(T o) where T : Object
        {
            _made.Add(o);
            return o;
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(target, value);

        private static void Invoke(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, null);

        private static Mesh Triangle(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
            mesh.triangles = new[] { 0, 1, 2 };
            mesh.RecalculateNormals();
            return mesh;
        }

        [SetUp]
        public void SetUp()
        {
            _root = Track(new GameObject("Target"));
            _shell = _root.AddComponent<HitShell>();

            _boneA = new GameObject("BoneA").transform;
            _boneB = new GameObject("BoneB").transform;
            _boneA.SetParent(_root.transform, false);
            _boneB.SetParent(_boneA, false);

            var skin = new GameObject("Body");
            skin.transform.SetParent(_root.transform, false);
            skin.transform.localPosition = new Vector3(1f, 0f, 0f);
            skin.transform.localScale = Vector3.one * 2f;
            _skinned = skin.AddComponent<SkinnedMeshRenderer>();
            _skinMesh = Track(Triangle("Skin"));
            _skinMesh.boneWeights = new[]
            {
                new BoneWeight { boneIndex0 = 0, weight0 = 1f },
                new BoneWeight { boneIndex0 = 1, weight0 = 1f },
                new BoneWeight { boneIndex0 = 1, weight0 = 1f },
            };
            _skinMesh.bindposes = new[] { Matrix4x4.identity, Matrix4x4.identity };
            _skinned.sharedMesh = _skinMesh;
            _skinned.bones = new[] { _boneA, _boneB };
            _skinned.rootBone = _boneA;
            _skinned.localBounds = new Bounds(new Vector3(0.5f, 0.5f, 0f), new Vector3(3f, 3f, 3f));

            var prop = new GameObject("Prop");
            prop.transform.SetParent(_root.transform, false);
            _staticMesh = Track(Triangle("Prop"));
            prop.AddComponent<MeshFilter>().sharedMesh = _staticMesh;
            _static = prop.AddComponent<MeshRenderer>();

            var label = new GameObject("Label");
            label.transform.SetParent(_root.transform, false);
            label.AddComponent<TextMesh>();

            _material = Track(new Material(Shader.Find("Hidden/InternalErrorShader")) { name = "TestShell" });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private SpellDefinition Spell(Material material)
        {
            var spell = Track(ScriptableObject.CreateInstance<SpellDefinition>());
            Set(spell, "effects", new SpellDefinition.SpellEffects { hitShellMaterial = material });
            return spell;
        }

        private static HitInfo Hit(Vector3 point, SpellDefinition spell, int damage = 5) =>
            new HitInfo(damage, null, point, Vector3.up, spell);

        private static Vector4 Vec(Renderer r, string name)
        {
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            return block.GetVector(name);
        }

        private static float Num(Renderer r, string name)
        {
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            return block.GetFloat(name);
        }

        [Test]
        public void Shells_are_built_per_source_renderer_for_every_slot_and_skip_labels()
        {
            _shell.Play(Hit(Vector3.zero, Spell(_material)));
            Assert.AreEqual(3, _shell.SlotCount);
            for (var i = 0; i < _shell.SlotCount; i++)
            {
                var shells = _shell.ShellRenderers(i);
                Assert.AreEqual(2, shells.Count, "one skinned + one static, no TextMesh label");
                Assert.AreEqual(1, shells.OfType<SkinnedMeshRenderer>().Count());
                Assert.AreEqual(1, shells.Count(s => s is MeshRenderer));
            }
            Assert.AreEqual(2 + 6 + 1, _root.GetComponentsInChildren<Renderer>(true).Length,
                "originals (2) + shells (6) + the label's own renderer (1)");
        }

        [Test]
        public void Building_twice_does_not_mirror_the_shells_again()
        {
            var spell = Spell(_material);
            _shell.Play(Hit(Vector3.zero, spell));
            var before = _root.GetComponentsInChildren<Renderer>(true).Length;
            _shell.Play(Hit(Vector3.zero, spell));
            Assert.AreEqual(before, _root.GetComponentsInChildren<Renderer>(true).Length);
        }

        [Test]
        public void A_skinned_shell_shares_the_mesh_bones_root_bone_and_bounds()
        {
            _shell.Play(Hit(Vector3.zero, Spell(_material)));
            var shell = _shell.ShellRenderers(0).OfType<SkinnedMeshRenderer>().Single();
            Assert.AreSame(_skinMesh, shell.sharedMesh);
            CollectionAssert.AreEqual(_skinned.bones, shell.bones);
            Assert.AreSame(_boneA, shell.rootBone);
            Assert.AreEqual(_skinned.localBounds, shell.localBounds);
        }

        [Test]
        public void A_static_shell_uses_the_same_mesh_and_follows_the_source_transform()
        {
            _shell.Play(Hit(Vector3.zero, Spell(_material)));
            var shell = _shell.ShellRenderers(0).OfType<MeshRenderer>().Single();
            Assert.AreSame(_staticMesh, shell.GetComponent<MeshFilter>().sharedMesh);
            _static.transform.position = new Vector3(4f, 0f, 0f);
            Assert.AreEqual(4f, shell.transform.position.x, 1e-5f, "the shell is parented to the source");
        }

        [Test]
        public void Shells_cast_no_shadows_use_no_probes_and_stay_hidden_until_played()
        {
            _shell.Play(Hit(Vector3.zero, Spell(_material)));
            foreach (var shell in _shell.ShellRenderers(1))
            {
                Assert.AreEqual(ShadowCastingMode.Off, shell.shadowCastingMode);
                Assert.IsFalse(shell.receiveShadows);
                Assert.AreEqual(LightProbeUsage.Off, shell.lightProbeUsage);
                Assert.IsFalse(shell.enabled, "an unused slot stays hidden");
            }
            foreach (var shell in _shell.ShellRenderers(0))
            {
                Assert.IsTrue(shell.enabled);
                Assert.AreSame(_material, shell.sharedMaterial);
            }
        }

        [Test]
        public void The_hit_point_is_sent_in_each_renderers_object_space()
        {
            _shell.Play(Hit(new Vector3(3f, 0f, 0f), Spell(_material)));
            var skinned = _shell.ShellRenderers(0).OfType<SkinnedMeshRenderer>().Single();
            var stat = _shell.ShellRenderers(0).OfType<MeshRenderer>().Single();
            // Body sits at x = 1 with scale 2: the world point (3,0,0) is (1,0,0) in its object space.
            var s = Vec(skinned, "_HitPoint");
            Assert.AreEqual(1f, s.x, 1e-4f);
            Assert.AreEqual(0f, s.y, 1e-4f);
            // The prop is at the origin with scale 1.
            Assert.AreEqual(3f, Vec(stat, "_HitPoint").x, 1e-4f);
        }

        [Test]
        public void A_new_hit_starts_at_progress_zero_with_full_fade_and_a_seed()
        {
            _shell.Play(Hit(Vector3.zero, Spell(_material)));
            var r = _shell.ShellRenderers(0)[0];
            Assert.AreEqual(0f, Num(r, "_Progress"), 1e-5f);
            Assert.AreEqual(1f, Num(r, "_Fade"), 1e-5f);
            Assert.IsFalse(float.IsNaN(Num(r, "_Seed")));
        }

        [Test]
        public void A_hit_without_a_spell_or_without_a_shell_material_does_nothing()
        {
            _shell.Play(Hit(Vector3.zero, null));
            _shell.Play(Hit(Vector3.zero, Spell(null)));
            Assert.AreEqual(0, _shell.ActiveSlots);
            Assert.AreEqual(3, _root.GetComponentsInChildren<Renderer>(true).Length, "nothing was even built");
        }

        [Test]
        public void Hits_fill_free_slots_first_then_reuse_the_oldest()
        {
            var spell = Spell(_material);
            var order = new List<int>();
            for (var i = 0; i < 5; i++)
            {
                _shell.Play(Hit(Vector3.zero, spell));
                order.Add(_shell.LastSlot);
            }
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 0, 1 }, order);
            Assert.AreEqual(3, _shell.ActiveSlots);
        }

        [Test]
        public void Progress_and_fade_follow_the_timeline_and_the_slot_is_freed_when_done()
        {
            Set(_shell, "spreadSeconds", 0.2f);
            Set(_shell, "holdSeconds", 0.3f);
            Set(_shell, "fadeSeconds", 0.5f);
            _shell.Play(Hit(Vector3.zero, Spell(_material)));
            var r = _shell.ShellRenderers(0)[0];

            _shell.Step(0.2f);
            Assert.AreEqual(1f, Num(r, "_Progress"), 1e-4f);
            Assert.AreEqual(1f, Num(r, "_Fade"), 1e-4f);
            _shell.Step(0.55f);
            Assert.AreEqual(0.5f, Num(r, "_Fade"), 1e-3f);
            Assert.IsTrue(_shell.IsSlotActive(0));

            _shell.Step(0.5f);
            Assert.IsFalse(_shell.IsSlotActive(0));
            Assert.AreEqual(0, _shell.ActiveSlots);
            foreach (var shell in _shell.ShellRenderers(0)) Assert.IsFalse(shell.enabled);
        }

        [Test]
        public void A_freed_slot_is_the_first_one_reused()
        {
            Set(_shell, "spreadSeconds", 0.1f);
            Set(_shell, "holdSeconds", 0f);
            Set(_shell, "fadeSeconds", 0.1f);
            var spell = Spell(_material);
            _shell.Play(Hit(Vector3.zero, spell));
            _shell.Play(Hit(Vector3.zero, spell));
            _shell.Step(0.25f);
            _shell.Play(Hit(Vector3.zero, spell));
            Assert.AreEqual(0, _shell.LastSlot);
        }

        [Test]
        public void Bad_durations_and_steps_do_not_throw()
        {
            Set(_shell, "spreadSeconds", float.NaN);
            Set(_shell, "holdSeconds", -1f);
            Set(_shell, "fadeSeconds", float.PositiveInfinity);
            _shell.Play(Hit(Vector3.zero, Spell(_material)));
            Assert.DoesNotThrow(() => _shell.Step(0.1f));
            Assert.DoesNotThrow(() => _shell.Step(float.NaN));
            Assert.DoesNotThrow(() => _shell.Step(-1f));
        }

        // Wiring: the spell asset, the prefabs and the dummy.

        [Test]
        public void Fire_uses_the_fire_shell_material()
        {
            var fire = AssetDatabase.LoadAssetAtPath<SpellDefinition>(FirePath);
            Assert.IsNotNull(fire.Effects.hitShellMaterial);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Material>(MaterialPath), fire.Effects.hitShellMaterial);
        }

        [TestCase(DummyPath)]
        [TestCase(ShooterDummyPath)]
        public void Both_training_dummy_prefabs_have_a_hit_shell(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, path);
            Assert.IsNotNull(prefab.GetComponent<HitShell>(), path);
        }

        private GameObject NewDummy(bool withShell)
        {
            var dummy = Track((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(DummyPath)));
            if (!withShell) Object.DestroyImmediate(dummy.GetComponent<HitShell>());
            Invoke(dummy.GetComponent<TrainingDummy>(), "Awake");
            return dummy;
        }

        [Test]
        public void A_training_dummy_forwards_every_hit_to_its_hit_shell()
        {
            var dummy = NewDummy(true);
            var shell = dummy.GetComponent<HitShell>();
            dummy.GetComponent<TrainingDummy>().TakeHit(Hit(dummy.transform.position + Vector3.up, Spell(_material), 10));
            Assert.AreEqual(1, shell.ActiveSlots);
        }

        [Test]
        public void A_training_dummy_forwards_the_killing_hit_too()
        {
            var dummy = NewDummy(true);
            var shell = dummy.GetComponent<HitShell>();
            dummy.GetComponent<TrainingDummy>().TakeHit(Hit(dummy.transform.position + Vector3.up, Spell(_material), 1000));
            Assert.AreEqual(1, shell.ActiveSlots);
        }

        [Test]
        public void A_training_dummy_without_a_hit_shell_still_takes_hits()
        {
            var dummy = NewDummy(false);
            var td = dummy.GetComponent<TrainingDummy>();
            var before = td.CurrentHealth;
            Assert.DoesNotThrow(() => td.TakeHit(Hit(dummy.transform.position, Spell(_material), 10)));
            Assert.Less(td.CurrentHealth, before);
        }

        [Test]
        public void Renderers_on_inactive_objects_are_not_mirrored()
        {
            var beam = new GameObject("Beam");
            beam.transform.SetParent(_root.transform, false);
            beam.AddComponent<MeshFilter>().sharedMesh = _staticMesh;
            beam.AddComponent<MeshRenderer>();
            beam.SetActive(false);

            _shell.Play(Hit(Vector3.zero, Spell(_material)));

            Assert.AreEqual(2, _shell.ShellRenderers(0).Count, "only the skinned body and the prop");
            Assert.IsNull(beam.transform.Find("HitShell_0"));
        }

        [TestCase(typeof(MagicShield))]
        [TestCase(typeof(SpellBeam))]
        [TestCase(typeof(HexFall.Player.Spells.ChargeOrb))]
        public void Effect_visuals_are_never_mirrored_even_when_active_and_enabled(System.Type effect)
        {
            var fx = new GameObject("Effect");
            fx.transform.SetParent(_root.transform, false);
            fx.AddComponent<MeshFilter>().sharedMesh = _staticMesh;
            fx.AddComponent<MeshRenderer>();
            fx.AddComponent(effect);
            var child = new GameObject("Child");
            child.transform.SetParent(fx.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = _staticMesh;
            child.AddComponent<MeshRenderer>();

            _shell.Play(Hit(Vector3.zero, Spell(_material)));

            Assert.AreEqual(2, _shell.ShellRenderers(0).Count);
            Assert.IsNull(fx.transform.Find("HitShell_0"));
            Assert.IsNull(child.transform.Find("HitShell_0"));
        }

        [TestCase("Assets/_Project/Prefabs/Characters/PlayerWizard.prefab")]
        [TestCase("Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab")]
        public void The_wizards_body_shell_wraps_no_shield_beam_or_orb(string path)
        {
            var wizard = Track((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path)));
            var body = wizard.GetComponent<HitShell>();
            body.Play(Hit(Vector3.zero, Spell(_material)));

            Assert.Greater(body.ShellRenderers(0).Count, 0);
            foreach (var shell in body.ShellRenderers(0))
            {
                Assert.IsNull(shell.GetComponentInParent<MagicShield>(true), shell.transform.parent.name);
                Assert.IsNull(shell.GetComponentInParent<SpellBeam>(true), shell.transform.parent.name);
                Assert.IsNull(shell.GetComponentInParent<HexFall.Player.Spells.ChargeOrb>(true), shell.transform.parent.name);
                Assert.IsTrue(shell.gameObject.activeInHierarchy, shell.transform.parent.name);
            }
        }

        [Test]
        public void A_shield_shell_mirrors_only_the_shields_own_sphere_even_while_it_is_hidden()
        {
            var sphere = Track(new GameObject("Shield"));
            sphere.transform.SetParent(_root.transform, false);
            sphere.AddComponent<MeshFilter>().sharedMesh = _staticMesh;
            var sphereRenderer = sphere.AddComponent<MeshRenderer>();
            sphereRenderer.enabled = false;
            sphere.AddComponent<MagicShield>();
            var ring = new GameObject("Ring");
            ring.transform.SetParent(sphere.transform, false);
            ring.AddComponent<MeshFilter>().sharedMesh = _staticMesh;
            ring.AddComponent<MeshRenderer>();
            var shieldShell = sphere.AddComponent<HitShell>();
            Set(shieldShell, "target", HitShell.ShellTarget.Shield);

            shieldShell.Play(Hit(Vector3.zero, Spell(_material)));

            Assert.AreEqual(1, shieldShell.ShellRenderers(0).Count);
            Assert.AreSame(sphere.transform, shieldShell.ShellRenderers(0)[0].transform.parent);
            Assert.AreEqual(1, shieldShell.ActiveSlots);
        }

        [TestCase("Assets/_Project/Prefabs/Characters/PlayerWizard.prefab")]
        [TestCase("Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab")]
        public void The_wizards_shield_carries_its_own_shield_shell(string path)
        {
            var wizard = Track((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path)));
            var shield = wizard.GetComponentInChildren<MagicShield>(true);
            var shell = shield.GetComponent<HitShell>();

            Assert.IsNotNull(shell);
            Assert.AreEqual(HitShell.ShellTarget.Shield, shell.Target);
            Assert.AreEqual(HitShell.ShellTarget.Body, wizard.GetComponent<HitShell>().Target);
        }
    }
}

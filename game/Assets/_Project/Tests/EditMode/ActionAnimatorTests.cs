using System;
using System.Linq;
using System.Reflection;
using HexFall.Player;
using HexFall.Player.Actions;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HexFall.UI.Tests
{
    // The UpperBody layer is code-driven by the action machine: these checks keep AC_WizardThirdPerson
    // in step with the ActionAnimatorBridge that ships on the PlayerWizard prefab.
    public class ActionAnimatorTests
    {
        private const string ControllerPath = "Assets/_Project/Animation/AC_WizardThirdPerson.controller";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Characters/PlayerWizard.prefab";
        private static readonly string[] RetiredTriggers = { "Attack", "Parry" };

        private AnimatorController _controller;
        private ActionAnimatorBridge _bridge;

        [SetUp]
        public void Load()
        {
            _controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            Assert.IsNotNull(_controller);
            Assert.IsNotNull(player);
            _bridge = player.GetComponent<ActionAnimatorBridge>();
        }

        private AnimatorStateMachine UpperBody =>
            _controller.layers.First(l => l.name == ActionAnimatorBridge.UpperBodyLayerName).stateMachine;

        [Test]
        public void PlayerPrefabHasTheActionBridge()
        {
            Assert.IsNotNull(_bridge);
        }

        [Test]
        public void EveryActionStateIsMapped()
        {
            foreach (ActionStateId id in Enum.GetValues(typeof(ActionStateId)))
                Assert.IsNotNull(_bridge.StateNameFor(id), id.ToString());
        }

        [Test]
        public void EveryMappedStateExistsOnTheUpperBodyLayer()
        {
            var names = UpperBody.states.Select(s => s.state.name).ToList();
            foreach (var required in _bridge.RequiredAnimatorStates())
                CollectionAssert.Contains(names, required);
        }

        [Test]
        public void UpperBodyLayerHasNoTriggerDrivenTransitions()
        {
            Assert.IsEmpty(UpperBody.anyStateTransitions);
            foreach (var entry in UpperBody.states)
                Assert.IsEmpty(entry.state.transitions, $"{entry.state.name} must only be left by code");
        }

        [Test]
        public void ActionTriggerParametersAreRetired()
        {
            var names = _controller.parameters.Select(p => p.name).ToList();
            foreach (var trigger in RetiredTriggers)
                CollectionAssert.DoesNotContain(names, trigger);
        }
    }

    // A dead player's UpperBody layer is cleared and kept on Empty, so an action in flight cannot override the death pose.
    public class ActionAnimatorDeathTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Characters/PlayerWizard.prefab";
        private const string FirePath = "Assets/_Project/Spells/Spell_Fire.asset";

        private Scene _scene;
        private GameObject _wizard;
        private PlayerCombat _combat;
        private ActionAnimatorBridge _bridge;
        private Animator _animator;
        private int _layer;

        private static void Invoke(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, null);

        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.NewPreviewScene();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            _wizard = (GameObject)PrefabUtility.InstantiatePrefab(prefab, _scene);
            _combat = _wizard.GetComponent<PlayerCombat>();
            _bridge = _wizard.GetComponent<ActionAnimatorBridge>();
            _animator = _wizard.GetComponent<Animator>();
            _animator.Rebind();
            foreach (var shield in _wizard.GetComponentsInChildren<MagicShield>(true)) Invoke(shield, "Awake");
            Invoke(_combat, "Awake");
            Invoke(_bridge, "Awake");
            Invoke(_bridge, "Subscribe");
            _layer = _animator.GetLayerIndex(ActionAnimatorBridge.UpperBodyLayerName);
            _combat.SetSpell(AssetDatabase.LoadAssetAtPath<SpellDefinition>(FirePath));
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_wizard);
            foreach (var bolt in UnityEngine.Object.FindObjectsByType<Bolt>(FindObjectsInactive.Include)) UnityEngine.Object.DestroyImmediate(bolt.gameObject);
            BoltPool.Clear();
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        // The state the layer is on, or heading to while it cross-fades.
        private int CurrentOrNextState() =>
            (_animator.IsInTransition(_layer) ? _animator.GetNextAnimatorStateInfo(_layer) : _animator.GetCurrentAnimatorStateInfo(_layer))
                .shortNameHash;

        [Test]
        public void DyingMidActionFadesTheLayerToEmpty()
        {
            _combat.Attack();
            _animator.Update(0.0f);
            Assert.AreEqual(Animator.StringToHash("Charge"), CurrentOrNextState());

            _bridge.SetDead(true);
            _animator.Update(0.0f);

            Assert.AreEqual(Animator.StringToHash("Empty"), CurrentOrNextState());
        }

        [Test]
        public void ActionChangesWhileDeadDoNotPlay()
        {
            _bridge.SetDead(true);
            _animator.Update(0.0f);

            _combat.Attack();
            _animator.Update(0.0f);

            Assert.AreEqual(Animator.StringToHash("Empty"), CurrentOrNextState());
        }

        [Test]
        public void ActionChangesPlayAgainAfterTheRevive()
        {
            _bridge.SetDead(true);
            _bridge.SetDead(false);

            _combat.Attack();
            _animator.Update(0.0f);

            Assert.AreEqual(Animator.StringToHash("Charge"), CurrentOrNextState());
        }

        [Test]
        public void DyingTwiceFadesOnce()
        {
            _combat.Attack();
            _animator.Update(0.0f);
            _bridge.SetDead(true);
            _animator.Update(0.5f);
            Assert.IsFalse(_animator.IsInTransition(_layer), "the first fade has finished");

            _bridge.SetDead(true);
            _animator.Update(0.0f);

            Assert.IsFalse(_animator.IsInTransition(_layer), "no second fade");
        }
    }
}

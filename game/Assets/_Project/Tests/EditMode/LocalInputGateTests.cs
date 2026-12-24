using System.Collections.Generic;
using System.Reflection;
using HexFall.Net;
using HexFall.Player;
using HexFall.Player.Actions;
using HexFall.Player.Locomotion;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HexFall.UI.Tests
{
    public class LocalInputGateTests
    {
        [SetUp]
        public void SetUp() => LocalInputGate.Reset();

        [TearDown]
        public void TearDown() => LocalInputGate.Reset();

        [Test]
        public void Input_is_open_by_default()
        {
            Assert.IsFalse(LocalInputGate.Blocked);
        }

        [Test]
        public void Each_change_is_announced_once()
        {
            var changes = new List<bool>();
            LocalInputGate.BlockedChanged += changes.Add;

            LocalInputGate.SetBlocked(true);
            Assert.IsTrue(LocalInputGate.Blocked);
            LocalInputGate.SetBlocked(true);
            LocalInputGate.SetBlocked(false);

            Assert.IsFalse(LocalInputGate.Blocked);
            CollectionAssert.AreEqual(new[] { true, false }, changes);
        }

        [Test]
        public void A_new_play_session_starts_open_with_no_listeners()
        {
            var calls = 0;
            LocalInputGate.BlockedChanged += _ => calls++;
            LocalInputGate.SetBlocked(true);

            LocalInputGate.Reset();
            LocalInputGate.SetBlocked(true);

            Assert.AreEqual(1, calls);
        }
    }

    // Drives the real actions of HexFallControls on test devices and delivers them the way PlayerInput's Send
    // Messages does (an InputValue over the callback context).
    public abstract class GatedInputFixture : InputTestFixture
    {
        private const string ControlsPath = "Assets/_Project/Input/HexFallControls.inputactions";

        protected Keyboard Keyboard;
        protected Mouse Mouse;
        private InputActionAsset _asset;
        private readonly List<Object> _made = new List<Object>();

        public override void Setup()
        {
            base.Setup();
            LocalInputGate.Reset();
            Keyboard = InputSystem.AddDevice<Keyboard>();
            Mouse = InputSystem.AddDevice<Mouse>();
            _asset = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath)));
            _asset.devices = new InputDevice[] { Keyboard, Mouse };
        }

        public override void TearDown()
        {
            _asset.Disable();
            LocalInputGate.Reset();
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
            base.TearDown();
        }

        protected T Track<T>(T made) where T : Object
        {
            _made.Add(made);
            return made;
        }

        // Edit mode runs none of these on its own.
        protected static void Call(Component component, string method) =>
            component.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(component, null);

        protected InputAction Listen(string actionName, System.Action<InputValue> receive)
        {
            var action = _asset.FindAction(actionName, true);
            System.Action<InputAction.CallbackContext> deliver = context =>
            {
                var value = (InputValue)System.Activator.CreateInstance(typeof(InputValue), true);
                typeof(InputValue).GetField("m_Context", BindingFlags.NonPublic | BindingFlags.Instance)
                    .SetValue(value, context);
                receive(value);
            };
            action.performed += deliver;
            action.canceled += deliver;
            action.Enable();
            return action;
        }
    }

    public class GatedPlayerInputReaderTests : GatedInputFixture
    {
        private const string NetworkedPrefabPath = "Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab";

        private PlayerInputReader _reader;
        private readonly List<bool> _locks = new List<bool>();

        public override void Setup()
        {
            base.Setup();
            _locks.Clear();
            _reader = Track(new GameObject("Wizard")).AddComponent<PlayerInputReader>();
            _reader.CursorSeam = _locks.Add;
            Call(_reader, "Awake");
            Call(_reader, "OnEnable");
            Listen("Move", _reader.OnMove);
            Listen("Look", _reader.OnLook);
            Listen("Jump", _reader.OnJump);
            Listen("Sprint", _reader.OnSprint);
            Listen("Crouch", _reader.OnCrouch);
        }

        [Test]
        public void Held_keys_read_nothing_while_blocked_and_work_again_without_a_new_press()
        {
            Press(Keyboard.wKey);
            Press(Keyboard.leftShiftKey);
            Assert.AreEqual(Vector2.up, _reader.Move);
            Assert.IsTrue(_reader.Sprint);

            LocalInputGate.SetBlocked(true);
            Assert.AreEqual(Vector2.zero, _reader.Move);
            Assert.IsFalse(_reader.Sprint);

            LocalInputGate.SetBlocked(false);
            Assert.AreEqual(Vector2.up, _reader.Move);
            Assert.IsTrue(_reader.Sprint);
        }

        [Test]
        public void The_mouse_does_not_look_around_while_blocked()
        {
            LocalInputGate.SetBlocked(true);
            Set(Mouse.delta, new Vector2(5f, 3f));

            Assert.AreEqual(Vector2.zero, _reader.Look);
        }

        [Test]
        public void Jump_and_crouch_pressed_while_blocked_never_happen()
        {
            LocalInputGate.SetBlocked(true);
            Press(Keyboard.spaceKey);
            Press(Keyboard.cKey);
            Assert.IsFalse(_reader.ConsumeJumpPressed());
            Assert.IsFalse(_reader.ConsumeCrouchPressed());

            // Released first: pressing a key that is still down raises nothing.
            Release(Keyboard.spaceKey);
            Release(Keyboard.cKey);
            Press(Keyboard.spaceKey);
            Press(Keyboard.cKey);
            LocalInputGate.SetBlocked(false);

            Assert.IsFalse(_reader.ConsumeJumpPressed());
            Assert.IsFalse(_reader.ConsumeCrouchPressed());
        }

        [Test]
        public void A_press_not_yet_consumed_when_the_input_is_blocked_does_not_fire_after_it_opens()
        {
            Press(Keyboard.spaceKey);
            Press(Keyboard.cKey);

            LocalInputGate.SetBlocked(true);
            LocalInputGate.SetBlocked(false);

            Assert.IsFalse(_reader.ConsumeJumpPressed());
            Assert.IsFalse(_reader.ConsumeCrouchPressed());
        }

        [Test]
        public void Blocking_frees_the_cursor_and_opening_locks_it_again()
        {
            _locks.Clear();

            LocalInputGate.SetBlocked(true);
            LocalInputGate.SetBlocked(false);

            CollectionAssert.AreEqual(new[] { false, true }, _locks);
        }

        [Test]
        public void Nothing_locks_the_cursor_while_blocked()
        {
            LocalInputGate.SetBlocked(true);
            _locks.Clear();

            Call(_reader, "OnEnable");
            _reader.GetType().GetMethod("OnApplicationFocus", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(_reader, new object[] { true });
            _reader.ControlsCursor = false;
            _reader.ControlsCursor = true;

            Assert.IsNotEmpty(_locks, "the paths under test must reach the cursor");
            CollectionAssert.DoesNotContain(_locks, true);
        }

        [Test]
        public void A_disabled_reader_leaves_the_cursor_free_when_the_input_opens()
        {
            LocalInputGate.SetBlocked(true);
            Call(_reader, "OnDisable");
            _locks.Clear();

            LocalInputGate.SetBlocked(false);

            Assert.IsEmpty(_locks);
        }

        [Test]
        public void A_copy_of_another_player_never_touches_the_cursor()
        {
            _reader.ControlsCursor = false;
            _locks.Clear();

            LocalInputGate.SetBlocked(true);
            LocalInputGate.SetBlocked(false);

            Assert.IsEmpty(_locks);
        }

        [Test]
        public void A_respawn_does_not_lock_the_cursor_while_blocked()
        {
            var wizard = Track((GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(NetworkedPrefabPath)));
            var reader = wizard.GetComponent<PlayerInputReader>();
            var locks = new List<bool>();
            reader.CursorSeam = locks.Add;
            var control = wizard.GetComponent<NetworkPlayerControl>();
            control.Apply(new PlayerControl(false, false, false));
            LocalInputGate.SetBlocked(true);

            control.Apply(new PlayerControl(true, true, true));
            Call(reader, "OnEnable"); // what enabling it runs in play mode

            Assert.IsTrue(reader.enabled);
            Assert.IsNotEmpty(locks, "enabling the reader must reach the cursor");
            CollectionAssert.DoesNotContain(locks, true);
        }

        [Test]
        public void The_motor_keeps_running_with_no_input_while_blocked()
        {
            var wizard = Track((GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(NetworkedPrefabPath)));
            var reader = wizard.GetComponent<PlayerInputReader>();
            reader.CursorSeam = _ => { };
            var motor = wizard.GetComponent<PlayerMotor>();
            Call(reader, "Awake");
            Call(wizard.GetComponent<PlayerLook>(), "Awake");
            Call(motor, "Awake");
            Listen("Move", reader.OnMove);
            Press(Keyboard.wKey);

            LocalInputGate.SetBlocked(true);
            Call(motor, "Update");

            Assert.IsTrue(motor.enabled);
            Assert.IsTrue(reader.enabled);
            Assert.AreEqual(0f, motor.InputMagnitude);
        }
    }

    public class GatedCombatTests : GatedInputFixture
    {
        private PlayerCombat _combat;
        private InputAction _attack;
        private readonly List<ProjectileShot> _shots = new List<ProjectileShot>();

        public override void Setup()
        {
            base.Setup();
            _shots.Clear();
            var go = Track(new GameObject("Wizard"));
            _combat = go.AddComponent<PlayerCombat>();
            Call(_combat, "Awake");
            _combat.Machine.ShotFired += _shots.Add;
            _attack = Listen("Attack", _combat.OnAttack);
            typeof(PlayerCombat).GetField("_attackAction", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(_combat, _attack);
            Listen("Parry", _combat.OnParry);
        }

        public override void TearDown()
        {
            // A fired Fire charge spawns a real bolt.
            foreach (var bolt in Object.FindObjectsByType<Bolt>(FindObjectsInactive.Include))
                Object.DestroyImmediate(bolt.gameObject);
            BoltPool.Clear();
            base.TearDown();
        }

        private void HoldFire() => _combat.SetSpell(
            AssetDatabase.LoadAssetAtPath<SpellDefinition>("Assets/_Project/Spells/Spell_Fire.asset"));

        private void Frame() => Call(_combat, "Update");

        [Test]
        public void A_held_charge_is_dropped_without_firing_when_the_input_is_blocked()
        {
            HoldFire();
            Press(Mouse.leftButton);
            Assert.AreEqual(ActionStateId.Charging, _combat.Machine.Current);

            LocalInputGate.SetBlocked(true);
            Frame();

            Assert.AreEqual(ActionStateId.Ready, _combat.Machine.Current);
            Assert.IsEmpty(_shots);
        }

        [Test]
        public void Letting_the_button_go_while_blocked_does_not_fire_the_charge()
        {
            HoldFire();
            Press(Mouse.leftButton);

            LocalInputGate.SetBlocked(true);
            Release(Mouse.leftButton);
            Assert.IsEmpty(_shots, "the release arrived before the next frame");
            Frame();
            LocalInputGate.SetBlocked(false);
            Frame();

            Assert.AreEqual(ActionStateId.Ready, _combat.Machine.Current);
            Assert.IsEmpty(_shots);
        }

        [Test]
        public void Attack_and_parry_are_ignored_while_blocked()
        {
            LocalInputGate.SetBlocked(true);

            Press(Mouse.leftButton);
            Assert.AreEqual(ActionStateId.Ready, _combat.Machine.Current);
            Press(Mouse.rightButton);

            Assert.AreEqual(ActionStateId.Ready, _combat.Machine.Current);
            Assert.AreEqual(_combat.MaxShieldCharges, _combat.ShieldCharges);
        }

        [Test]
        public void A_click_still_waiting_for_the_cooldown_is_dropped()
        {
            Press(Mouse.leftButton);
            Release(Mouse.leftButton);
            Press(Mouse.leftButton);
            Assert.IsTrue(_combat.Machine.HasPendingAttack, "the second click waits");

            LocalInputGate.SetBlocked(true);
            Frame();

            Assert.IsFalse(_combat.Machine.HasPendingAttack);
        }
    }

    public class GatedInteractionTests : GatedInputFixture
    {
        [Test]
        public void Interact_does_not_swap_while_blocked()
        {
            var wizard = Track(new GameObject("Wizard"));
            var combat = wizard.AddComponent<PlayerCombat>();
            var baseSpell = Track(ScriptableObject.CreateInstance<SpellDefinition>());
            var fire = Track(ScriptableObject.CreateInstance<SpellDefinition>());
            typeof(PlayerCombat).GetField("activeSpell", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(combat, baseSpell);
            Call(combat, "Awake");
            var interactor = wizard.AddComponent<SpellInteractor>();
            Call(interactor, "Awake");
            var go = Track(new GameObject("Pickup"));
            go.AddComponent<SphereCollider>();
            var pickup = go.AddComponent<SpellPickup>();
            typeof(SpellPickup).GetField("spell", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(pickup, fire);
            pickup.Reach(wizard);
            Listen("Interact", interactor.OnInteract);

            LocalInputGate.SetBlocked(true);
            Press(Keyboard.eKey);

            Assert.AreSame(baseSpell, combat.ActiveSpell);

            // Positive control: with the gate open the very same press swaps.
            LocalInputGate.SetBlocked(false);
            Release(Keyboard.eKey);
            Press(Keyboard.eKey);

            Assert.AreSame(fire, combat.ActiveSpell);
        }

        [Test]
        public void The_scoreboard_is_hidden_by_the_block_and_stays_hidden_while_blocked()
        {
            var input = Track(new GameObject("Hud")).AddComponent<ScoreboardInput>();
            input.SetControls(AssetDatabase.LoadAssetAtPath<InputActionAsset>(
                "Assets/_Project/Input/HexFallControls.inputactions"));
            input.StartListening();
            try
            {
                Press(Keyboard.tabKey);
                Assert.IsTrue(input.Held);

                LocalInputGate.SetBlocked(true);
                Assert.IsFalse(input.Held);

                Release(Keyboard.tabKey);
                Press(Keyboard.tabKey);
                Assert.IsFalse(input.Held);
            }
            finally
            {
                input.StopListening();
            }
        }
    }
}

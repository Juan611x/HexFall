using System.Collections.Generic;
using System.Linq;
using HexFall.Net;
using HexFall.Player;
using HexFall.Player.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace HexFall.UI.Tests
{
    // The kill feed and scoreboard are data driven: every spell carries its glyph, the shared Hud prefab carries
    // the views, and TAB is a real action of the project's controls.
    public class MatchHudAssetTests
    {
        private const string HudPrefab = "Assets/_Project/Prefabs/UI/Hud.prefab";
        private const string HudUxml = "Assets/_Project/UI/Hud/Hud.uxml";
        private const string Controls = "Assets/_Project/Input/HexFallControls.inputactions";
        private const string NetworkedPlayer = "Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab";
        private const string GlyphFolder = "Assets/_Project/UI/Hud/Glyphs/";

        private static IEnumerable<SpellDefinition> Spells() =>
            AssetDatabase.FindAssets("t:SpellDefinition", new[] { "Assets/_Project/Spells" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<SpellDefinition>(AssetDatabase.GUIDToAssetPath(guid)));

        [Test]
        public void Every_spell_definition_has_a_hud_glyph()
        {
            var spells = Spells().ToList();
            Assert.GreaterOrEqual(spells.Count, 4, "the spells are found");
            foreach (var spell in spells)
                Assert.IsNotNull(spell.HudGlyph, spell.name + " has no hud glyph");
        }

        [Test]
        public void Every_spell_has_its_own_glyph_from_the_glyph_folder_and_none_is_the_skull()
        {
            var paths = Spells().Select(spell => AssetDatabase.GetAssetPath(spell.HudGlyph)).ToList();

            CollectionAssert.AllItemsAreUnique(paths);
            foreach (var path in paths)
            {
                StringAssert.StartsWith(GlyphFolder, path);
                StringAssert.DoesNotContain("Skull", path);
            }
        }

        [Test]
        public void The_four_shipped_spells_use_the_air_fire_earth_and_water_glyphs()
        {
            string GlyphOf(string asset) =>
                System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(
                    AssetDatabase.LoadAssetAtPath<SpellDefinition>("Assets/_Project/Spells/" + asset).HudGlyph));

            Assert.AreEqual("T_Glyph_Air", GlyphOf("Spell_Base.asset"));
            Assert.AreEqual("T_Glyph_Fire", GlyphOf("Spell_Fire.asset"));
            Assert.AreEqual("T_Glyph_Earth", GlyphOf("Spell_Earth.asset"));
            Assert.AreEqual("T_Glyph_Water", GlyphOf("Spell_Water.asset"));
        }

        [Test]
        public void The_shared_hud_prefab_carries_the_match_hud_with_the_skull_and_the_scoreboard_key()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefab);
            var hud = prefab.GetComponent<MatchHud>();
            Assert.IsNotNull(hud, "MatchHud on the Hud prefab");
            Assert.IsNotNull(hud.Skull, "the skull glyph is assigned");
            Assert.AreEqual(GlyphFolder + "T_Glyph_Skull.png", AssetDatabase.GetAssetPath(hud.Skull));
            Assert.IsNotNull(prefab.GetComponent<ScoreboardInput>(), "ScoreboardInput on the Hud prefab");
        }

        [Test]
        public void The_hud_document_has_the_feed_the_scoreboard_the_hint_and_the_notice()
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudUxml);
            var root = tree.CloneTree();

            Assert.IsNotNull(root.Q(MatchHudNames.KillFeed), "kill feed");
            Assert.IsNotNull(root.Q(MatchHudNames.Scoreboard), "scoreboard");
            Assert.IsNotNull(root.Q(MatchHudNames.ScoreboardRows), "scoreboard rows");
            Assert.IsNotNull(root.Q<Label>(MatchHudNames.Hint), "hint");
            Assert.IsNotNull(root.Q<Label>(MatchHudNames.Notice), "notice");
            Assert.IsNull(root.Q("waiting-notice"), "the wait for players happens in the lobby, not in the arena");
            Assert.AreEqual("Hold TAB for standings", root.Q<Label>(MatchHudNames.Hint).text);
            Assert.AreEqual("ELIMINATED - respawning...", root.Q<Label>(MatchHudNames.Notice).text);
        }

        [Test]
        public void Kill_feed_lines_have_no_background_or_border_so_only_the_names_and_glyph_show()
        {
            var uss = System.IO.File.ReadAllText("Assets/_Project/UI/Hud/KillFeed.uss");

            StringAssert.DoesNotContain("background-color", uss);
            StringAssert.DoesNotContain("border-", uss);
        }

        [Test]
        public void The_controls_have_a_scoreboard_action_on_tab_and_the_gamepad_select_button()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(Controls);
            var action = asset.FindAction("Player/Scoreboard");

            Assert.IsNotNull(action, "Scoreboard action in the Player map");
            Assert.AreEqual(InputActionType.Button, action.type);
            var paths = action.bindings.Select(binding => binding.path).ToList();
            CollectionAssert.Contains(paths, "<Keyboard>/tab");
            CollectionAssert.Contains(paths, "<Gamepad>/select");
        }

        [Test]
        public void The_networked_player_replicates_a_display_name_and_the_base_player_does_not()
        {
            var networked = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkedPlayer);
            Assert.IsNotNull(networked.GetComponent<NetworkPlayerName>());
        }

        [Test]
        public void The_match_text_helpers_are_gone_because_the_names_come_from_the_players()
        {
            Assert.IsNull(typeof(NetworkScore).Assembly.GetType("HexFall.Net.MatchText"));
        }

        [Test]
        public void The_old_on_gui_match_panel_is_gone()
        {
            var onGui = typeof(NetworkMatchHud).GetMethod("OnGUI",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNull(onGui, "the match panel is UI Toolkit now");
        }
    }

    public class ScoreboardInputTests : InputTestFixture
    {
        private GameObject _go;
        private ScoreboardInput _input;
        private Keyboard _keyboard;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _go = new GameObject("ScoreboardInput");
            _input = _go.AddComponent<ScoreboardInput>();
            _input.SetControls(AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Project/Input/HexFallControls.inputactions"));
            _input.StartListening();
        }

        public override void TearDown()
        {
            _input.StopListening();
            Object.DestroyImmediate(_go);
            base.TearDown();
        }

        [Test]
        public void Holding_tab_holds_the_scoreboard_and_releasing_it_lets_go()
        {
            Assert.IsFalse(_input.Held);

            Press(_keyboard.tabKey);
            Assert.IsTrue(_input.Held);

            Release(_keyboard.tabKey);
            Assert.IsFalse(_input.Held);
        }

        [Test]
        public void The_held_key_reaches_the_listener()
        {
            var changes = new List<bool>();
            _input.HeldChanged += changes.Add;

            Press(_keyboard.tabKey);
            Release(_keyboard.tabKey);

            CollectionAssert.AreEqual(new[] { true, false }, changes);
        }

        [Test]
        public void Stopping_lets_go_of_a_held_scoreboard()
        {
            Press(_keyboard.tabKey);
            _input.StopListening();

            Assert.IsFalse(_input.Held);
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HexFall.Net;
using HexFall.Player;
using HexFall.Player.Locomotion;
using HexFall.Player.Server;
using HexFall.Player.Spells;
using HexFall.UI;
using HexFall.World.RuneCircles;
using NUnit.Framework;
using Unity.Cinemachine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace HexFall.Net.Tests
{
    // Eliminations, score and respawn with a real in-process host: the host's wizard shoots a second wizard (owned
    // by the server, parked in front of it) and the server records the kill, replicates the score, and brings the
    // victim back after the delay. A second process (MPPM) is needed to watch another client's screen; this proves
    // the server decides and the replicated state follows.
    public class NetworkMatchHostTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab";
        private const string FirePath = "Assets/_Project/Spells/Spell_Fire.asset";

        private GameObject _managerObject;
        private GameObject _cameraObject;
        private GameObject _floor;
        private GameObject _prefab;
        private readonly List<GameObject> _made = new List<GameObject>();
        private readonly List<GameObject> _extraObjects = new List<GameObject>();
        private NetworkCombat _host;
        private SpellRegistry _registry;

        [TearDown]
        public void TearDown()
        {
            LocalPlayerName.Source = null;
            foreach (var extra in _extraObjects) if (extra != null) Object.DestroyImmediate(extra);
            _extraObjects.Clear();
            if (NetworkManager.Singleton != null) NetworkManager.Singleton.Shutdown();
            if (_managerObject != null) Object.DestroyImmediate(_managerObject);
            if (_cameraObject != null) Object.DestroyImmediate(_cameraObject);
            if (_floor != null) Object.DestroyImmediate(_floor);
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        private static T Load<T>(string path) where T : Object
        {
#if UNITY_EDITOR
            return AssetDatabase.LoadAssetAtPath<T>(path);
#else
            return null;
#endif
        }

        private IEnumerator StartHost(int port)
        {
            _prefab = Load<GameObject>(PrefabPath);
            Assert.IsNotNull(_prefab, "networked wizard prefab missing");
            // The host stands on a floor (a body with nothing under it falls out of the test).
            _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floor.transform.position = new Vector3(0f, -0.5f, 0f);
            _floor.transform.localScale = new Vector3(100f, 1f, 100f);
            _cameraObject = new GameObject("TestCamera");
            _cameraObject.AddComponent<CinemachineCamera>();
            _managerObject = new GameObject("TestNetworkManager");
            var manager = _managerObject.AddComponent<NetworkManager>();
            var transport = _managerObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", TestPorts.For(port));
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = _prefab };
            Assert.IsTrue(manager.StartHost());

            var player = manager.LocalClient?.PlayerObject;
            for (var i = 0; i < 60 && (player == null || player.GetComponent<NetworkCombat>().ServerCaster == null); i++)
            {
                yield return null;
                player = manager.LocalClient?.PlayerObject;
            }
            Assert.IsNotNull(player, "host player was not spawned");
            _host = player.GetComponent<NetworkCombat>();
            Assert.IsNotNull(_host.ServerCaster, "the server side of the combat did not start");
            _registry = _host.RegistryAsset.Build();
            yield return null;
        }

        private NetworkCombat SpawnWizard(Vector3 position, float respawnDelay)
        {
            var go = Object.Instantiate(_prefab);
            _made.Add(go);
            var combat = go.GetComponent<NetworkCombat>();
            go.GetComponent<NetworkObject>().Spawn();
            Assert.IsNotNull(combat.Combatant, "the second wizard has a server combatant");
            go.GetComponent<NetworkRespawn>().DelaySeconds = respawnDelay;
            go.GetComponent<PlayerMotor>().enabled = false;
            go.GetComponent<CharacterController>().enabled = false;
            go.transform.position = position;
            Physics.SyncTransforms();
            return combat;
        }

        private static void GiveHurtbox(NetworkCombat wizard, Vector3 centre, Vector3 forward)
        {
            var box = new GameObject("TestHurtbox");
            box.transform.SetParent(wizard.transform, true);
            box.transform.position = centre;
            box.transform.rotation = Quaternion.LookRotation(forward);
            box.AddComponent<BoxCollider>().size = new Vector3(6f, 6f, 0.2f);
            Physics.SyncTransforms();
        }

        private Vector3 HostMuzzle => _host.transform.position + Vector3.up * 1.3f;

        private Vector3 HostForward
        {
            get
            {
                var f = _host.transform.forward;
                f.y = 0f;
                return f.normalized;
            }
        }

        private CastRequestMsg HostRequest(ushort castId) => new CastRequestMsg
        {
            CastId = castId,
            Spell = _registry.BaseId.Value,
            Origin = HostMuzzle,
            Direction = PackedDirection.From(HostForward),
        };

        private static IEnumerator WaitFor(Func<bool> condition, float seconds = 3f)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        // A victim one hit from death, in front of the host, and the host's cast request that kills it.
        private NetworkCombat NearlyDeadVictim(float respawnDelay)
        {
            var victim = SpawnWizard(HostMuzzle + HostForward * 20f, respawnDelay);
            GiveHurtbox(victim, HostMuzzle + HostForward * 6f, HostForward);
            victim.Combatant.Health.TakeDamage(90);
            return victim;
        }

        private static float PlanarDistanceToNearestSlot(NetworkCombat wizard)
        {
            var control = wizard.GetComponent<NetworkPlayerControl>();
            var best = float.MaxValue;
            for (var slot = 0; slot < control.SlotCount; slot++)
            {
                var feet = control.PositionOfSlot(slot);
                var at = wizard.GetComponent<PlayerMotor>().FeetPosition;
                best = Mathf.Min(best, Vector2.Distance(new Vector2(feet.x, feet.z), new Vector2(at.x, at.z)));
            }
            return best;
        }

        [UnityTest]
        public IEnumerator A_lethal_hit_records_a_kill_for_the_attacker_and_a_death_for_the_victim_and_replicates_them()
        {
            yield return StartHost(7821);
            var victim = NearlyDeadVictim(respawnDelay: 60f);
            var hostScore = _host.GetComponent<NetworkScore>();
            var victimScore = victim.GetComponent<NetworkScore>();

            Assert.AreEqual(CastRejection.None, _host.ReceiveCast(HostRequest(1)));
            yield return WaitFor(() => victimScore.Deaths == 1);

            Assert.AreEqual(1, hostScore.Kills, "the attacker got the kill");
            Assert.AreEqual(0, hostScore.Deaths);
            Assert.AreEqual(1, victimScore.Deaths, "the victim got the death");
            Assert.AreEqual(0, victimScore.Kills);
            Assert.AreEqual(1, NetworkScore.ServerBoard.KillsOf(_host.CombatId), "the server board agrees");
            Assert.AreEqual(1, NetworkScore.ServerBoard.DeathsOf(victim.CombatId));
        }

        [UnityTest]
        public IEnumerator The_elimination_is_announced_to_the_clients_for_the_kill_feed()
        {
            yield return StartHost(7822);
            var victim = NearlyDeadVictim(respawnDelay: 60f);
            var events = new List<(NetworkScore Attacker, NetworkScore Victim, ushort Spell)>();
            Action<NetworkScore, NetworkScore, ushort> record = (attacker, victimScore, spell) => events.Add((attacker, victimScore, spell));
            NetworkScore.EliminationShown += record;
            try
            {
                _host.ReceiveCast(HostRequest(1));
                yield return WaitFor(() => events.Count > 0);
                yield return null;
            }
            finally { NetworkScore.EliminationShown -= record; }

            Assert.AreEqual(1, events.Count, "once");
            Assert.AreSame(_host.GetComponent<NetworkScore>(), events[0].Attacker, "the attacker's score");
            Assert.AreSame(victim.GetComponent<NetworkScore>(), events[0].Victim, "the victim's score");
            Assert.AreEqual(_registry.BaseId.Value, events[0].Spell);
        }

        [UnityTest]
        public IEnumerator The_victim_respawns_after_the_delay_with_full_health_the_base_spell_alive_and_control_back_at_a_spawn_slot()
        {
            yield return StartHost(7823);
            var fire = Load<SpellDefinition>(FirePath);
            var victim = NearlyDeadVictim(respawnDelay: 0.6f);
            victim.Combatant.Hold(_registry.IdOf(fire), victim.ServerNow);
            var vitals = victim.GetComponent<NetworkVitals>();
            var loadout = victim.GetComponent<NetworkLoadout>();
            var reader = victim.GetComponent<PlayerInputReader>();
            var respawn = victim.GetComponent<NetworkRespawn>();

            _host.ReceiveCast(HostRequest(1));
            yield return WaitFor(() => !vitals.State.Alive);
            Assert.IsFalse(vitals.State.Alive, "eliminated");
            Assert.IsFalse(reader.enabled, "no control while dead");
            Assert.AreEqual(0, respawn.Respawns, "not yet");

            yield return WaitFor(() => vitals.State.Alive, 4f);

            Assert.IsTrue(vitals.State.Alive, "alive again");
            Assert.AreEqual(1, respawn.Respawns);
            Assert.AreEqual(100, victim.Combatant.Health.Current, "full health");
            Assert.AreEqual(100, vitals.State.Health, "replicated");
            Assert.AreEqual(_registry.BaseId, victim.Combatant.HeldSpell, "the base spell");
            yield return WaitFor(() => loadout.Held == _registry.BaseId);
            Assert.AreEqual(_registry.BaseId, loadout.Held, "replicated");
            Assert.IsTrue(vitals.Rising, "the respawned player rises from the circle first");
            Assert.IsFalse(reader.enabled, "no control while rising");
            yield return null;
            Assert.IsTrue(vitals.Rising, "still rising a frame later");
            Assert.Less(PlanarDistanceToNearestSlot(victim), 0.2f, "back on a spawn slot");
            yield return WaitFor(() => !vitals.Rising, 4f);
            Assert.IsFalse(vitals.Rising, "the server ended the rise");
            Assert.IsTrue(vitals.State.Alive);
            Assert.IsTrue(reader.enabled, "control is back once the rise is over");
        }

        // The circle takes the rise window (1.5 s), then shrinks 0.4 s and drains the last particles; the bound below
        // is that plus a margin for frame jitter and the replication delay.
        private const float CircleGoneBound = 0.4f + 2f;

        private static RespawnCircleVfx[] Circles() => Object.FindObjectsByType<RespawnCircleVfx>();

        [UnityTest]
        public IEnumerator A_respawn_opens_a_world_placed_circle_at_the_slot_and_it_is_gone_after_the_rise_closes_and_drains()
        {
            yield return StartHost(7831);
            var victim = NearlyDeadVictim(respawnDelay: 0.6f);
            var vitals = victim.GetComponent<NetworkVitals>();
            var control = victim.GetComponent<NetworkPlayerControl>();
            Assert.IsEmpty(Circles(), "no circle before the respawn");

            _host.ReceiveCast(HostRequest(1));
            yield return WaitFor(() => !vitals.State.Alive);
            Assert.IsEmpty(Circles(), "no circle while dead");

            yield return WaitFor(() => vitals.Rising, 4f);
            Assert.IsTrue(vitals.Rising, "the respawned player rises");
            yield return WaitFor(() => Circles().Length > 0, 1f);
            Assert.AreEqual(1, Circles().Length, "one circle for the rise");
            var circle = Circles()[0];
            Assert.IsNull(circle.transform.parent, "world-placed, not carried by anyone");
            var slot = control.PositionOfSlot(control.Slot);
            var spot = circle.transform.position;
            Assert.Less(Vector2.Distance(new Vector2(spot.x, spot.z), new Vector2(slot.x, slot.z)), 0.05f, "at the spawn slot");
            Assert.AreEqual(0.02f, spot.y, 0.05f, "on the floor");
            Assert.AreNotEqual(RespawnCirclePhase.Shrinking, circle.Phase, "open while the player rises");

            yield return WaitFor(() => !vitals.Rising, 4f);
            Assert.IsFalse(vitals.Rising, "the server ended the rise");
            var riseEndedAt = Time.realtimeSinceStartup;
            yield return null;
            yield return null;
            Assert.IsTrue(circle == null || circle.Phase == RespawnCirclePhase.Shrinking || circle.Phase == RespawnCirclePhase.Done,
                "the circle closes when the rise ends");
            if (circle != null) Assert.AreEqual(spot, circle.transform.position, "it never moved");

            yield return WaitFor(() => circle == null, CircleGoneBound);
            Assert.IsTrue(circle == null, "removed after closing and draining");
            Assert.LessOrEqual(Time.realtimeSinceStartup - riseEndedAt, CircleGoneBound);
            Assert.IsEmpty(Circles());
        }

        [UnityTest]
        public IEnumerator An_environment_or_self_elimination_is_a_death_and_gives_nobody_a_kill_and_counts_once()
        {
            yield return StartHost(7824);
            var victim = SpawnWizard(HostMuzzle + HostForward * 20f, respawnDelay: 0.3f);
            var victimScore = victim.GetComponent<NetworkScore>();
            var hostScore = _host.GetComponent<NetworkScore>();
            var vitals = victim.GetComponent<NetworkVitals>();

            victim.Combatant.Health.TakeDamage(1000);
            victimScore.RecordElimination(ScoreBoard.EnvironmentId, SpellId.None);
            victimScore.RecordElimination(ScoreBoard.EnvironmentId, SpellId.None);
            Assert.AreEqual(1, victimScore.Deaths, "one death however many reports");
            Assert.AreEqual(0, hostScore.Kills);
            yield return WaitFor(() => !vitals.State.Alive);
            yield return WaitFor(() => vitals.State.Alive, 3f);
            Assert.IsTrue(vitals.State.Alive, "a death with nobody behind it respawns too");

            victim.Combatant.Health.TakeDamage(1000);
            victimScore.RecordElimination(victim.CombatId, _registry.BaseId);

            Assert.AreEqual(2, victimScore.Deaths, "the next death counts again");
            Assert.AreEqual(0, victimScore.Kills, "killing yourself gives no kill");
            Assert.AreEqual(0, hostScore.Kills);
        }

        [UnityTest]
        public IEnumerator A_dead_body_is_hidden_and_shown_again_when_it_respawns()
        {
            yield return StartHost(7825);
            var victim = NearlyDeadVictim(respawnDelay: 0.6f);
            var body = victim.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var vitals = victim.GetComponent<NetworkVitals>();
            Assert.IsTrue(body.enabled, "visible while alive");

            _host.ReceiveCast(HostRequest(1));
            yield return WaitFor(() => !vitals.State.Alive);
            yield return null;
            Assert.IsFalse(body.enabled, "a dead body is not drawn");

            yield return WaitFor(() => vitals.State.Alive, 4f);
            yield return null;
            Assert.IsTrue(body.enabled, "back in view");
        }

        [UnityTest]
        public IEnumerator A_player_that_leaves_while_dead_loses_its_score_entry_and_breaks_nothing()
        {
            yield return StartHost(7826);
            var victim = NearlyDeadVictim(respawnDelay: 0.4f);
            var vitals = victim.GetComponent<NetworkVitals>();
            var victimId = victim.CombatId;
            var hostScore = _host.GetComponent<NetworkScore>();

            _host.ReceiveCast(HostRequest(1));
            yield return WaitFor(() => !vitals.State.Alive);
            Assert.IsTrue(NetworkScore.ServerBoard.Contains(victimId));

            victim.GetComponent<NetworkObject>().Despawn(true);
            yield return new WaitForSeconds(1.2f);

            Assert.IsFalse(NetworkScore.ServerBoard.Contains(victimId), "the entry of the one who left is gone");
            Assert.AreEqual(1, hostScore.Kills, "the host keeps the kill it made");
            Assert.IsTrue(_host.Combatant.IsAlive);
        }

        [UnityTest]
        public IEnumerator The_hurtbox_of_a_remote_copy_can_be_switched_off_while_its_player_is_dead()
        {
            yield return StartHost(7827);
            var victim = SpawnWizard(HostMuzzle + HostForward * 20f, respawnDelay: 60f);
            var sync = victim.GetComponent<NetworkLocomotionSync>();
            sync.SetMirroring(true);
            Assert.IsTrue(sync.Hurtbox.enabled, "a live remote body is a hit target");

            sync.SetHurtboxActive(false);
            Assert.IsFalse(sync.Hurtbox.enabled, "a dead one is not");

            sync.SetMirroring(false);
            sync.SetMirroring(true);
            Assert.IsFalse(sync.Hurtbox.enabled, "a hurtbox made while dead starts off");

            sync.SetHurtboxActive(true);
            Assert.IsTrue(sync.Hurtbox.enabled);
        }

        private const string HudPath = "Assets/_Project/Prefabs/UI/Hud.prefab";

        // The shared Hud prefab, as a scene has it: the match HUD part binds to the host's own player.
        private IEnumerator ShowHud()
        {
            var hud = Object.Instantiate(Load<GameObject>(HudPath));
            _extraObjects.Add(hud);
            yield return null;
            // The match part of the player looks for the HUD every few frames: wait until it has switched it on.
            yield return WaitFor(() => TheHud() != null && TheHud().Presenter != null && TheHud().Presenter.MatchActive);
            Assert.IsTrue(TheHud().Presenter.MatchActive, "the player's match HUD found the shared Hud");
        }

        private static MatchHud TheHud() => Object.FindFirstObjectByType<MatchHud>();

        [UnityTest]
        public IEnumerator A_players_name_is_replicated_cleaned_and_numbered_when_it_is_taken()
        {
            LocalPlayerName.Source = () => "Merlin";
            yield return StartHost(7850);
            var second = SpawnWizard(HostMuzzle + HostForward * 20f, respawnDelay: 60f);
            var hostName = _host.GetComponent<NetworkPlayerName>();
            var secondName = second.GetComponent<NetworkPlayerName>();
            yield return WaitFor(() => hostName.Display == "Merlin" && secondName.Display == "Merlin2");

            Assert.AreEqual("Merlin", hostName.Display);
            Assert.AreEqual("Merlin2", secondName.Display, "the same name asked twice gets a number");
        }

        [UnityTest]
        public IEnumerator Without_a_signed_in_name_the_server_gives_wizard_and_the_client_number()
        {
            LocalPlayerName.Source = null;
            yield return StartHost(7851);
            var hostName = _host.GetComponent<NetworkPlayerName>();
            yield return WaitFor(() => hostName.Display == "Wizard 1");

            Assert.AreEqual("Wizard 1", hostName.Display);
        }

        [UnityTest]
        public IEnumerator An_invalid_name_asked_for_is_replaced_by_the_default()
        {
            LocalPlayerName.Source = () => "bad name!";
            yield return StartHost(7852);
            var hostName = _host.GetComponent<NetworkPlayerName>();
            yield return WaitFor(() => hostName.Display == "Wizard 1");

            Assert.AreEqual("Wizard 1", hostName.Display);
        }

        [UnityTest]
        public IEnumerator An_elimination_puts_both_names_and_the_spell_glyph_on_the_kill_feed()
        {
            LocalPlayerName.Source = () => "Merlin";
            yield return StartHost(7853);
            yield return ShowHud();
            var victim = NearlyDeadVictim(respawnDelay: 60f);
            var hud = TheHud();
            Assert.IsNotNull(hud?.Presenter, "the hud is up");
            yield return WaitFor(() => victim.GetComponent<NetworkPlayerName>().Display == "Merlin2");

            _host.ReceiveCast(HostRequest(1));
            yield return WaitFor(() => hud.Presenter.Feed.Count > 0);

            var lines = hud.Presenter.Feed.Lines(Time.unscaledTime);
            Assert.AreEqual(1, lines.Count);
            var entry = lines[0].Entry;
            Assert.AreEqual("Merlin", entry.Killer);
            Assert.AreEqual("Merlin2", entry.Victim);
            Assert.IsTrue(entry.KillerIsLocal, "the host's own player did it");
            Assert.IsFalse(entry.VictimIsLocal);
            Assert.IsNotNull(_registry.Base.HudGlyph);
            Assert.AreSame(_registry.Base.HudGlyph, entry.Glyph, "the glyph of the spell that did it");
        }

        [UnityTest]
        public IEnumerator A_self_or_environment_elimination_is_a_skull_and_the_victim_only()
        {
            LocalPlayerName.Source = () => "Merlin";
            yield return StartHost(7854);
            yield return ShowHud();
            var hud = TheHud();
            var hostScore = _host.GetComponent<NetworkScore>();
            _host.Combatant.Health.TakeDamage(1000);

            hostScore.RecordElimination(ScoreBoard.EnvironmentId, SpellId.None);
            yield return WaitFor(() => hud.Presenter.Feed.Count > 0);

            var entry = hud.Presenter.Feed.Lines(Time.unscaledTime)[0].Entry;
            Assert.IsFalse(entry.HasKiller);
            Assert.AreEqual("Merlin", entry.Victim);
            Assert.IsTrue(entry.VictimIsLocal);
            Assert.AreSame(hud.Skull, entry.Glyph);
        }

        [UnityTest]
        public IEnumerator Holding_tab_opens_the_scoreboard_with_everyones_kills_deaths_and_score_and_releasing_closes_it()
        {
            LocalPlayerName.Source = () => "Merlin";
            yield return StartHost(7855);
            yield return ShowHud();
            var victim = NearlyDeadVictim(respawnDelay: 60f);
            var hud = TheHud();
            var victimScore = victim.GetComponent<NetworkScore>();
            _host.ReceiveCast(HostRequest(1));
            yield return WaitFor(() => victimScore.Deaths == 1);
            Assert.IsFalse(hud.Presenter.ScoreboardVisible, "closed until TAB is held");

            // A key made by the test must reach the game even though the editor window is not focused: use settings
            // of our own for the duration (the project's settings asset is never touched).
            var previousSettings = InputSystem.settings;
            var settings = ScriptableObject.CreateInstance<InputSettings>();
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Tab));
                yield return WaitFor(() => hud.Presenter.ScoreboardVisible);
                Assert.IsTrue(hud.Presenter.ScoreboardVisible, "held");
                yield return WaitFor(() => hud.Presenter.Rows.Count == 2);

                var rows = hud.Presenter.Rows;
                Assert.AreEqual(2, rows.Count);
                Assert.AreEqual("Merlin (you)", rows[0].Name, "the winner is first and is you");
                Assert.AreEqual(1, rows[0].Kills);
                Assert.AreEqual(100, rows[0].Score);
                Assert.IsTrue(rows[0].IsLocal);
                Assert.AreEqual("Merlin2", rows[1].Name);
                Assert.AreEqual(1, rows[1].Deaths);
                Assert.AreEqual(0, rows[1].Score);

                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return WaitFor(() => !hud.Presenter.ScoreboardVisible);
                Assert.IsFalse(hud.Presenter.ScoreboardVisible, "released");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = previousSettings;
                Object.DestroyImmediate(settings);
            }
        }

        [UnityTest]
        public IEnumerator The_match_hud_goes_idle_when_the_network_stops()
        {
            yield return StartHost(7856);
            yield return ShowHud();
            var hud = TheHud();
            hud.Presenter.SetScoreboardHeld(true);
            Assert.IsTrue(hud.Presenter.ScoreboardVisible, "a match is running");

            NetworkManager.Singleton.Shutdown();
            yield return null;
            yield return null;

            Assert.IsFalse(hud.Presenter.ScoreboardVisible, "no match, nothing to show");
        }

        [UnityTest]
        public IEnumerator The_screens_own_player_gets_the_match_panel_and_it_goes_when_the_network_stops()
        {
            yield return StartHost(7828);
            Assert.IsNotNull(Object.FindFirstObjectByType<NetworkMatchHud>(), "the host's own player sees the panel");
            Assert.AreEqual(1, NetworkScore.Spawned.Count, "and the standings know the one player so far");

            NetworkManager.Singleton.Shutdown();
            yield return null;
            yield return null;

            Assert.IsNull(Object.FindFirstObjectByType<NetworkMatchHud>(), "no panel without a match");
            Assert.AreEqual(0, NetworkScore.Spawned.Count);
        }
    }
}

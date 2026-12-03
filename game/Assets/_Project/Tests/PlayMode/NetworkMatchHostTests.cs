using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HexFall.Net;
using HexFall.Player;
using HexFall.Player.Locomotion;
using HexFall.Player.Server;
using HexFall.Player.Spells;
using NUnit.Framework;
using Unity.Cinemachine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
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
        private NetworkCombat _host;
        private SpellRegistry _registry;

        [TearDown]
        public void TearDown()
        {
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
            transport.SetConnectionData("127.0.0.1", (ushort)port);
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
            var events = new List<(ulong Attacker, ulong Victim, ushort Spell)>();
            Action<ulong, ulong, ushort> record = (attacker, victimClient, spell) => events.Add((attacker, victimClient, spell));
            NetworkScore.EliminationShown += record;
            try
            {
                _host.ReceiveCast(HostRequest(1));
                yield return WaitFor(() => events.Count > 0);
                yield return null;
            }
            finally { NetworkScore.EliminationShown -= record; }

            Assert.AreEqual(1, events.Count, "once");
            Assert.AreEqual(_host.OwnerClientId, events[0].Attacker);
            Assert.AreEqual(victim.OwnerClientId, events[0].Victim);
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
            Assert.IsTrue(reader.enabled, "control is back");
            yield return null;
            Assert.Less(PlanarDistanceToNearestSlot(victim), 0.2f, "back on a spawn slot");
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

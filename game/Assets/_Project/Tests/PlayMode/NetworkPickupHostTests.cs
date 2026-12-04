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
    // Server-side pickups with a real in-process host: the host's own wizard asks for pickups through the same
    // entry the owner's RPC calls, the server judges them, and the replicated state (held spell, availability,
    // health) follows. A second process (MPPM) is needed to watch another client; this proves the server decides.
    public class NetworkPickupHostTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Characters/PlayerWizard_Networked.prefab";
        private const string SpellPickupPath = "Assets/_Project/Prefabs/Pickups/Pickup_Spell.prefab";
        private const string PotionPath = "Assets/_Project/Prefabs/Pickups/Pickup_HealthPotion.prefab";
        private const string HubPath = "Assets/_Project/Prefabs/Net/PickupHub.prefab";
        private const string FirePath = "Assets/_Project/Spells/Spell_Fire.asset";
        private const string EarthPath = "Assets/_Project/Spells/Spell_Earth.asset";

        private GameObject _managerObject;
        private GameObject _cameraObject;
        private GameObject _prefab;
        private GameObject _hubObject;
        private GameObject _hubPrefab;
        private readonly List<GameObject> _made = new List<GameObject>();
        private NetworkCombat _host;
        private NetworkLoadout _loadout;
        private NetworkPickups _hub;
        private SpellRegistry _registry;

        [TearDown]
        public void TearDown()
        {
            if (NetworkManager.Singleton != null) NetworkManager.Singleton.Shutdown();
            if (_managerObject != null) Object.DestroyImmediate(_managerObject);
            if (_cameraObject != null) Object.DestroyImmediate(_cameraObject);
            if (_hubObject != null) Object.DestroyImmediate(_hubObject);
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
            _cameraObject = new GameObject("TestCamera");
            _cameraObject.AddComponent<CinemachineCamera>();
            _managerObject = new GameObject("TestNetworkManager");
            var manager = _managerObject.AddComponent<NetworkManager>();
            var transport = _managerObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", TestPorts.For(port));
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = _prefab };
            _hubPrefab = Load<GameObject>(HubPath);
            Assert.IsNotNull(_hubPrefab, "pickup hub prefab missing");
            manager.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = _hubPrefab });
            Assert.IsTrue(manager.StartHost());

            var player = manager.LocalClient?.PlayerObject;
            for (var i = 0; i < 60 && (player == null || player.GetComponent<NetworkCombat>().ServerCaster == null); i++)
            {
                yield return null;
                player = manager.LocalClient?.PlayerObject;
            }
            Assert.IsNotNull(player, "host player was not spawned");
            _host = player.GetComponent<NetworkCombat>();
            _loadout = player.GetComponent<NetworkLoadout>();
            Assert.IsNotNull(_loadout, "the networked wizard carries a NetworkLoadout");
            _registry = _host.RegistryAsset.Build();
            yield return null;
        }

        private Vector3 HostPosition => _host.transform.position;

        private static void SetField(object target, string field, object value)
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

        private SpellPickup NewSpellPickup(SpellDefinition spell, Vector3 at, float respawnSeconds = 20f)
        {
            var go = Object.Instantiate(Load<GameObject>(SpellPickupPath), at, Quaternion.identity);
            _made.Add(go);
            var pickup = go.GetComponent<SpellPickup>();
            SetField(pickup, "spell", spell);
            SetField(pickup, "respawnSeconds", respawnSeconds);
            Physics.SyncTransforms();
            return pickup;
        }

        private HealthPotionPickup NewPotion(Vector3 at)
        {
            var go = Object.Instantiate(Load<GameObject>(PotionPath), at, Quaternion.identity);
            _made.Add(go);
            Physics.SyncTransforms();
            return go.GetComponent<HealthPotionPickup>();
        }

        // The scene-level hub that owns the pickups of the level; spawned after the pickups exist, as a scene object is.
        private void SpawnHub()
        {
            _hubObject = Object.Instantiate(_hubPrefab);
            _hub = _hubObject.GetComponent<NetworkPickups>();
            _hubObject.GetComponent<NetworkObject>().Spawn();
            Assert.IsTrue(_hub.IsSpawned, "the hub did not spawn");
        }

        private NetworkCombat SpawnWizard(Vector3 position)
        {
            var go = Object.Instantiate(_prefab);
            _made.Add(go);
            go.GetComponent<NetworkObject>().Spawn();
            go.GetComponent<PlayerMotor>().enabled = false;
            go.GetComponent<CharacterController>().enabled = false;
            go.transform.position = position;
            Physics.SyncTransforms();
            return go.GetComponent<NetworkCombat>();
        }

        private static IEnumerator WaitFor(Func<bool> condition, float seconds = 3f)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator Taking_a_spell_pickup_changes_the_server_held_spell_and_the_replicated_one_and_the_pickup_respawns()
        {
            yield return StartHost(7811);
            var fire = Load<SpellDefinition>(FirePath);
            var fireId = _registry.IdOf(fire);
            var pickup = NewSpellPickup(fire, HostPosition + Vector3.right, respawnSeconds: 0.8f);
            SpawnHub();
            var id = _hub.IdOf(pickup);
            Assert.GreaterOrEqual(id, 0, "the hub knows the pickup");
            Assert.AreEqual(_registry.BaseId, _loadout.Held, "starts with the base spell");

            _loadout.RequestPickup((byte)id);
            yield return WaitFor(() => _loadout.Held == fireId);

            Assert.AreEqual(fireId, _host.Combatant.HeldSpell, "the server holds it");
            Assert.AreEqual(fireId, _loadout.Held, "and it is replicated");
            Assert.AreSame(fire, _host.GetComponent<PlayerCombat>().ActiveSpell, "the owner's combat uses the server's spell");
            yield return WaitFor(() => _hub.IsGone(id));
            Assert.IsTrue(_hub.IsGone(id), "gone for everyone");
            Assert.IsFalse(pickup.gameObject.activeSelf, "and shown gone");

            yield return WaitFor(() => !_hub.IsGone(id), 4f);
            Assert.IsFalse(_hub.IsGone(id), "it respawned");
            Assert.IsTrue(pickup.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator A_pickup_out_of_reach_is_refused_and_nothing_changes()
        {
            yield return StartHost(7812);
            var fire = Load<SpellDefinition>(FirePath);
            var pickup = NewSpellPickup(fire, HostPosition + Vector3.right * 30f);
            SpawnHub();
            var id = _hub.IdOf(pickup);
            var refusals = new List<PickupResult>();
            _loadout.PickupRefused += (pickupId, result) => refusals.Add(result);

            _loadout.RequestPickup((byte)id);
            yield return WaitFor(() => refusals.Count > 0);

            CollectionAssert.AreEqual(new[] { PickupResult.TooFar }, refusals);
            Assert.AreEqual(_registry.BaseId, _host.Combatant.HeldSpell);
            Assert.AreEqual(_registry.BaseId, _loadout.Held);
            Assert.IsFalse(_hub.IsGone(id));
            Assert.IsTrue(pickup.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator A_dead_player_is_refused()
        {
            yield return StartHost(7813);
            var fire = Load<SpellDefinition>(FirePath);
            var pickup = NewSpellPickup(fire, HostPosition + Vector3.right);
            SpawnHub();
            var id = _hub.IdOf(pickup);
            var refusals = new List<PickupResult>();
            _loadout.PickupRefused += (pickupId, result) => refusals.Add(result);
            _host.Combatant.Health.TakeDamage(1000);

            _loadout.RequestPickup((byte)id);
            yield return WaitFor(() => refusals.Count > 0);

            CollectionAssert.AreEqual(new[] { PickupResult.Dead }, refusals);
            Assert.AreEqual(_registry.BaseId, _host.Combatant.HeldSpell);
            Assert.IsFalse(_hub.IsGone(id));
        }

        [UnityTest]
        public IEnumerator A_pickup_someone_else_took_is_unavailable_for_everybody_else()
        {
            yield return StartHost(7814);
            var fire = Load<SpellDefinition>(FirePath);
            var pickup = NewSpellPickup(fire, HostPosition + Vector3.right);
            SpawnHub();
            var id = (byte)_hub.IdOf(pickup);
            var rival = SpawnWizard(HostPosition + Vector3.right * 1.5f);
            var rivalLoadout = rival.GetComponent<NetworkLoadout>();

            Assert.AreEqual(PickupResult.Collected, _loadout.ReceiveCollect(id));
            Assert.AreEqual(PickupResult.Unavailable, rivalLoadout.ReceiveCollect(id));

            Assert.AreEqual(_registry.BaseId, rival.Combatant.HeldSpell, "the rival got nothing");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Taking_another_spell_replaces_the_one_held_and_dying_back_to_respawn_restores_the_base_spell()
        {
            yield return StartHost(7815);
            var fire = Load<SpellDefinition>(FirePath);
            var earth = Load<SpellDefinition>(EarthPath);
            var firePickup = NewSpellPickup(fire, HostPosition + Vector3.right);
            var earthPickup = NewSpellPickup(earth, HostPosition + Vector3.left);
            SpawnHub();
            _loadout.ReceiveCollect((byte)_hub.IdOf(firePickup));
            yield return WaitFor(() => _loadout.Held == _registry.IdOf(fire));

            _loadout.ReceiveCollect((byte)_hub.IdOf(earthPickup));
            yield return WaitFor(() => _loadout.Held == _registry.IdOf(earth));
            Assert.AreSame(earth, _host.GetComponent<PlayerCombat>().ActiveSpell);

            _host.Combatant.Respawn(_host.ServerNow);
            yield return WaitFor(() => _loadout.Held == _registry.BaseId);
            Assert.AreEqual(_registry.BaseId, _loadout.Held, "the replicated spell follows a respawn");
            Assert.AreSame(_registry.Base, _host.GetComponent<PlayerCombat>().ActiveSpell);
        }

        [UnityTest]
        public IEnumerator A_healing_pickup_touched_by_a_hurt_owner_raises_the_replicated_health_and_is_gone()
        {
            yield return StartHost(7816);
            var potion = NewPotion(HostPosition + Vector3.forward);
            SpawnHub();
            var id = _hub.IdOf(potion);
            var vitals = _host.GetComponent<NetworkVitals>();
            _host.Combatant.Health.TakeDamage(60);
            yield return WaitFor(() => vitals.State.Health == 40);
            Assert.AreEqual(40, vitals.State.Health);

            _hub.Touched(potion, _host.gameObject);
            yield return WaitFor(() => vitals.State.Health == 100);

            Assert.AreEqual(100, _host.Combatant.Health.Current, "the server healed");
            Assert.AreEqual(100, vitals.State.Health, "and the replicated health follows");
            yield return WaitFor(() => _hub.IsGone(id));
            Assert.IsTrue(_hub.IsGone(id));
            Assert.IsFalse(potion.IsShown);
        }

        [UnityTest]
        public IEnumerator A_healing_pickup_is_not_spent_on_a_full_health_player()
        {
            yield return StartHost(7817);
            var potion = NewPotion(HostPosition + Vector3.forward);
            SpawnHub();
            var id = _hub.IdOf(potion);
            var refusals = new List<PickupResult>();
            _loadout.PickupRefused += (pickupId, result) => refusals.Add(result);

            _hub.Touched(potion, _host.gameObject);
            yield return WaitFor(() => refusals.Count > 0);

            CollectionAssert.AreEqual(new[] { PickupResult.NothingToGive }, refusals);
            Assert.IsFalse(_hub.IsGone(id));
            Assert.IsTrue(potion.IsShown);
        }

        [UnityTest]
        public IEnumerator The_owner_relays_interact_to_the_server_through_its_loadout()
        {
            yield return StartHost(7818);
            var fire = Load<SpellDefinition>(FirePath);
            var pickup = NewSpellPickup(fire, HostPosition + Vector3.right);
            SpawnHub();
            var interactor = _host.GetComponent<SpellInteractor>();

            Assert.AreSame(_loadout, interactor.Relay, "the loadout takes over the interactor of the owner");
            Assert.IsTrue(interactor.Relay.Relaying);

            _loadout.InteractWith(pickup);
            yield return WaitFor(() => _loadout.Held == _registry.IdOf(fire));

            Assert.AreEqual(_registry.IdOf(fire), _host.Combatant.HeldSpell);
        }

        [UnityTest]
        public IEnumerator Two_components_on_one_object_get_distinct_ids_in_component_order_and_a_second_discovery_agrees()
        {
            yield return StartHost(7819);
            var fire = Load<SpellDefinition>(FirePath);
            var both = new GameObject("PotionAndSpell");
            _made.Add(both);
            both.transform.position = HostPosition + Vector3.right * 3f;
            both.AddComponent<BoxCollider>();
            var spellFirst = both.AddComponent<SpellPickup>();
            SetField(spellFirst, "spell", fire);
            var potion = both.AddComponent<HealthPotionPickup>();
            var other = NewSpellPickup(fire, HostPosition + Vector3.left * 3f);
            Physics.SyncTransforms();

            SpawnHub();
            var ids = new[] { _hub.IdOf(spellFirst), _hub.IdOf(potion), _hub.IdOf(other) };
            Assert.That(ids, Is.All.GreaterThanOrEqualTo(0));
            Assert.AreEqual(3, new HashSet<int>(ids).Count, "every pickup has its own id");
            Assert.Less(ids[0], ids[1], "the SpellPickup is the earlier component of the object, so it comes first");

            _hubObject.GetComponent<NetworkObject>().Despawn(false);
            yield return null;
            _hubObject.GetComponent<NetworkObject>().Spawn();
            Assert.AreEqual(ids[0], _hub.IdOf(spellFirst), "a second discovery pass gives the same ids");
            Assert.AreEqual(ids[1], _hub.IdOf(potion));
            Assert.AreEqual(ids[2], _hub.IdOf(other));
        }

        [UnityTest]
        public IEnumerator A_spell_pickup_whose_spell_is_not_in_the_registry_is_reported()
        {
            yield return StartHost(7820);
            var stray = ScriptableObject.CreateInstance<SpellDefinition>();
            stray.name = "NotInTheRegistry";
            NewSpellPickup(stray, HostPosition + Vector3.right * 3f);

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("NotInTheRegistry.*not in the spell registry"));
            SpawnHub();
            yield return null;
            Object.DestroyImmediate(stray);
        }

        [UnityTest]
        public IEnumerator A_hub_with_no_registry_reports_every_spell_pickup()
        {
            yield return StartHost(7829);
            var fire = Load<SpellDefinition>(FirePath);
            NewSpellPickup(fire, HostPosition + Vector3.right * 3f);
            _hubObject = Object.Instantiate(_hubPrefab);
            SetField(_hubObject.GetComponent<NetworkPickups>(), "registryAsset", null);

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("no spell registry"));
            _hubObject.GetComponent<NetworkObject>().Spawn();
            yield return null;
        }

        [UnityTest]
        public IEnumerator A_collect_request_with_no_hub_is_refused_and_the_owner_is_told()
        {
            yield return StartHost(7830);
            var refusals = new List<PickupResult>();
            _loadout.PickupRefused += (pickupId, result) => refusals.Add(result);
            Assert.IsNull(NetworkPickups.Current);

            Assert.AreEqual(PickupResult.UnknownPickup, _loadout.ReceiveCollect(3));
            yield return WaitFor(() => refusals.Count > 0);

            CollectionAssert.AreEqual(new[] { PickupResult.UnknownPickup }, refusals);
        }
    }
}

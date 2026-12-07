using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace HexFall.Net
{
    // The phase of the match (Waiting <-> Running), owned by the server and shown to everyone. On the match server the
    // MatchCoordinator only brings everyone into the arena once enough players are connected, so this hub is the
    // safeguard that holds play (casts, parry, pickups) if the count drops below the minimum before the match starts,
    // and puts the match back to Waiting when nobody is left.
    //  - One scene-level object (a registered prefab placed in the scene, like the pickup hub), because the match is
    //    not any one player's: it exists before the first player does and outlives each of them.
    //  - Server: each network tick it counts the connected clients and asks MatchPhaseRules for the next phase. When
    //    the match starts it puts every score back to zero and every player back on a spawn slot with full vitals,
    //    so nobody carries what happened while the room was waiting.
    //  - Everyone: the phase and the player count are NetworkVariables (a byte each). A player who joins later reads
    //    the current phase when the hub spawns for it.
    //  - Sandbox: a host (the dev panel in the editor) plays alone, see HostPlaysAlone.
    //  - Gating: Current is null where no hub is spawned (offline, a bare test host), which allows play; with a hub,
    //    PlayAllowed is true only while Running. The server's checks (casts, parry, pickups) are the authority.
    [DisallowMultipleComponent]
    public sealed class NetworkMatchState : NetworkBehaviour
    {
        [Tooltip("Connected players needed to start the match.")]
        [SerializeField] private int minimumPlayers = MatchPhaseRules.DefaultMinimumPlayers;

        private readonly NetworkVariable<byte> _phase = new NetworkVariable<byte>(
            (byte)MatchPhase.Waiting, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<byte> _players = new NetworkVariable<byte>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // The hub of the spawned match (one per match); null before it spawns.
        public static NetworkMatchState Current { get; private set; }

        // True while play is allowed: no hub means no waiting room.
        public static bool PlayAllowed => Current == null || MatchPhaseRules.AllowsPlay(Current.Phase);

        public MatchPhase Phase => (MatchPhase)_phase.Value;

        // Connected players the server last counted.
        public int Players => _players.Value;

        public int MinimumPlayers
        {
            get => minimumPlayers;
            set => minimumPlayers = value;
        }

        // A host (the editor sandbox, a developer testing alone) plays without waiting for a second player; a dedicated
        // server never is a host, so the real waiting room is not affected. Set before the hub spawns.
        public bool HostPlaysAlone { get; set; } = true;

        // Server: the match just started (scores and players were reset).
        public event Action Started;

        public override void OnNetworkSpawn()
        {
            Current = this;
            if (!IsServer) return;
            NetworkManager.NetworkTickSystem.Tick += OnTick;
            OnTick();
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager != null && NetworkManager.NetworkTickSystem != null) NetworkManager.NetworkTickSystem.Tick -= OnTick;
            if (ReferenceEquals(Current, this)) Current = null;
        }

        private void OnTick()
        {
            if (!IsServer || !IsSpawned) return;
            ServerEvaluate(NetworkManager.ConnectedClientsIds.Count);
        }

        // Server: counts `connectedPlayers` and moves the phase when the rules say so. Public so a host test can
        // stand in for clients that cannot connect to a single in-process host.
        public void ServerEvaluate(int connectedPlayers)
        {
            if (!IsServer || !IsSpawned) return;
            _players.Value = (byte)Mathf.Clamp(connectedPlayers, 0, byte.MaxValue);
            var required = IsHost && HostPlaysAlone ? 1 : minimumPlayers;
            var next = MatchPhaseRules.Next(Phase, connectedPlayers, required);
            if (next == Phase) return;
            _phase.Value = (byte)next;
            if (next == MatchPhase.Running) StartMatch();
        }

        // A clean start: scores to zero, every player back on a slot of the ring with full vitals, in a fixed order
        // (by network object id) so two players never share a slot.
        private void StartMatch()
        {
            NetworkScore.ServerResetAll();

            var players = new List<NetworkRespawn>();
            foreach (var respawn in FindObjectsByType<NetworkRespawn>())
                if (respawn.IsSpawned && respawn.IsServer) players.Add(respawn);
            players.Sort((a, b) => a.NetworkObjectId.CompareTo(b.NetworkObjectId));
            for (var i = 0; i < players.Count; i++)
            {
                var combat = players[i].GetComponent<NetworkCombat>();
                players[i].ServerRestart(combat != null ? combat.ServerNow : 0f, i);
            }

            Started?.Invoke();
        }
    }
}

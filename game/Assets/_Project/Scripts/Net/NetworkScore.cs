using System;
using System.Collections.Generic;
using HexFall.Player.Server;
using Unity.Netcode;
using UnityEngine;

namespace HexFall.Net
{
    // Kills and deaths of one networked wizard (DD-024, DD-025), written by the server and read by everyone.
    //  - Server: this component listens to its own player's casts (NetworkCombat.HitDetected). A hit that took the
    //    last health of another player is an elimination: the server's one ScoreBoard (shared by every player's
    //    NetworkScore, ScoreBoard rules: every elimination is a death for the victim, a kill only for another
    //    player) is updated, the attacker's and the victim's counters are written, and the clients are told once
    //    (EliminationRpc, 10 bytes: the attacker's combat id and the spell id, server-only invoke) so a kill feed can show it. RecordElimination is also the
    //    entry for a death with nobody behind it (pass ScoreBoard.EnvironmentId).
    //  - Everyone: the counters are NetworkVariable<ushort> (2 bytes each, sent only when they change). Spawned
    //    lists every score on this machine, which is all the standings need; the owner also gets the match HUD.
    //  - Leaving: a player who leaves takes its entry with it (its object despawns, the server board forgets it).
    //    Kills it gave to others stay with them; a client that comes back is a new player with a zero score.
    //  - Respawn is NetworkRespawn's; it calls ServerRespawned so the next death of the same player counts again.
    [DisallowMultipleComponent]
    public sealed class NetworkScore : NetworkBehaviour
    {
        private static readonly List<NetworkScore> SpawnedScores = new List<NetworkScore>();
        private static ScoreBoard _board;
        private static int _boardUsers;

        private readonly NetworkVariable<ushort> _kills = new NetworkVariable<ushort>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<ushort> _deaths = new NetworkVariable<ushort>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private NetworkCombat _combat;
        private NetworkVitals _vitals;
        private NetworkMatchHud _hud;
        private bool _holdsBoard;
        private bool _deathCounted;

        // An elimination was announced to this machine: the attacker's score (null when no player is behind it, the
        // victim itself for a self-elimination), the victim's score and the spell id (0 for none).
        public static event Action<NetworkScore, NetworkScore, ushort> EliminationShown;

        // Every networked wizard's score spawned on this machine.
        public static IReadOnlyList<NetworkScore> Spawned => SpawnedScores;

        // Server: the board every NetworkScore reports to; null when none is spawned on a server.
        public static ScoreBoard ServerBoard => _board;

        public int Kills => _kills.Value;

        public int Deaths => _deaths.Value;

        // False only while the server says this player is dead.
        public bool IsAlive => _vitals == null || !_vitals.Published || _vitals.State.Alive;

        public override void OnNetworkSpawn()
        {
            _combat = GetComponent<NetworkCombat>();
            _vitals = GetComponent<NetworkVitals>();
            SpawnedScores.Add(this);
            if (IsServer)
            {
                _board ??= new ScoreBoard();
                _boardUsers++;
                _holdsBoard = true;
                _board.Register(_combat.CombatId);
                _combat.HitDetected += OnHit;
            }
            RefreshHud();
        }

        public override void OnNetworkDespawn() => Leave();

        public override void OnDestroy()
        {
            Leave();
            base.OnDestroy();
        }

        public override void OnGainedOwnership() => RefreshHud();

        public override void OnLostOwnership() => RefreshHud();

        private void Leave()
        {
            SpawnedScores.Remove(this);
            if (_hud != null) Destroy(_hud.gameObject);
            _hud = null;
            if (!_holdsBoard) return;
            _holdsBoard = false;
            if (_combat != null) _combat.HitDetected -= OnHit;
            if (_board != null && _combat != null) _board.Remove(_combat.CombatId);
            if (--_boardUsers <= 0)
            {
                _boardUsers = 0;
                _board = null;
            }
        }

        // Only the screen's own player (not a wizard the server happens to own) sees the match HUD; a dedicated server has no screen.
        private void RefreshHud()
        {
            var wanted = IsSpawned && IsClient && IsLocalPlayer;
            if (wanted && _hud == null) _hud = NetworkMatchHud.Create(this);
            else if (!wanted && _hud != null)
            {
                Destroy(_hud.gameObject);
                _hud = null;
            }
        }

        // Server: a hit of this player's cast. The one that took the last health of another player is its kill.
        private void OnHit(ServerHit hit)
        {
            if (!hit.Outcome.Eliminated) return;
            var victim = hit.Target is NetworkCombat struck ? struck.GetComponent<NetworkScore>() : null;
            if (victim != null) victim.RecordElimination(_combat.CombatId, hit.Record.Spell);
        }

        // Server: this player was eliminated by `attackerCombatId` (ScoreBoard.EnvironmentId for nobody, or its own
        // id for a self-elimination) with `spell`. Counts once per death; ServerRespawned re-arms it.
        public void RecordElimination(ulong attackerCombatId, SpellId spell)
        {
            if (!IsServer || !IsSpawned || _board == null || _deathCounted) return;
            _deathCounted = true;
            var victimId = _combat.CombatId;
            _board.RecordElimination(attackerCombatId, victimId);
            Publish(victimId);
            if (attackerCombatId != victimId && attackerCombatId != ScoreBoard.EnvironmentId) Publish(attackerCombatId);
            EliminationRpc(attackerCombatId, spell.Value);
        }

        // Server: a new match begins, so every player's kills and deaths (and the board behind them) go back to zero.
        public static void ServerResetAll()
        {
            _board?.Reset();
            foreach (var score in SpawnedScores)
            {
                if (score == null || !score.IsServer || !score.IsSpawned) continue;
                score._kills.Value = 0;
                score._deaths.Value = 0;
            }
        }

        // Server: the player is back; its next death is a new one.
        public void ServerRespawned() => _deathCounted = false;

        // Writes the board's numbers of one combat id into that player's replicated counters.
        private void Publish(ulong combatId)
        {
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(combatId, out var spawned)) return;
            var score = spawned.GetComponent<NetworkScore>();
            if (score == null) return;
            score._kills.Value = Clamp(_board.KillsOf(combatId));
            score._deaths.Value = Clamp(_board.DeathsOf(combatId));
        }

        private static ushort Clamp(int value) => (ushort)Mathf.Clamp(value, 0, ushort.MaxValue);

        // To every client (the host included), sent by the victim's score object: the victim is its owner.
        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void EliminationRpc(ulong attackerCombatId, ushort spell)
        {
            NetworkScore attacker = null;
            if (attackerCombatId != ScoreBoard.EnvironmentId
                && NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(attackerCombatId, out var spawned))
                attacker = spawned.GetComponent<NetworkScore>();
            EliminationShown?.Invoke(attacker, this, spell);
        }
    }
}

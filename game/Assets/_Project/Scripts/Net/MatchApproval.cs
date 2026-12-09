using System;
using System.Collections.Generic;
using Unity.Netcode;

namespace HexFall.Net
{
    // The server's connection approval: a client that asks for a seat in a full match is refused with
    // MatchCapacity.FullReason (the client reads it from NetworkManager.DisconnectReason). Netcode runs the callback
    // on a server or host only, but ConnectionApproval is part of the config hash a client sends, so the shipped
    // manager prefab enables it for both sides. MatchApprovalInstaller, on that prefab, installs this in Awake, so every
    // manager made from the prefab (dedicated server, the dev panel's host or server, and clients, which never invoke
    // it) has the callback.
    public sealed class MatchApproval
    {
        private readonly NetworkManager _manager;
        private readonly Func<int> _occupiedSeats;
        private readonly SeatLedger _ledger = new SeatLedger();

        private MatchApproval(NetworkManager manager, Func<int> occupiedSeats)
        {
            _manager = manager;
            _occupiedSeats = occupiedSeats;
        }

        // `occupiedSeats` replaces the real count of the manager's clients; tests use it to stand in for a full match.
        public static MatchApproval Install(NetworkManager manager, Func<int> occupiedSeats = null)
        {
            var approval = new MatchApproval(manager, occupiedSeats);
            manager.ConnectionApprovalCallback = approval.OnRequest;
            return approval;
        }

        // The decision. The host is never refused (it cannot be declined, and is the first seat); a refused client
        // gets no player object. `createPlayer` is whether the manager spawns the players itself: the dedicated
        // server clears its player prefab because the match room spawns them.
        public static void Respond(NetworkManager.ConnectionApprovalResponse response, ulong clientId, int occupiedSeats, bool createPlayer)
        {
            var approved = clientId == NetworkManager.ServerClientId || MatchCapacity.HasRoom(occupiedSeats);
            response.Approved = approved;
            response.CreatePlayerObject = approved && createPlayer;
            response.Pending = false;
            response.Reason = approved ? null : MatchCapacity.FullReason;
        }

        // The decision with the real occupancy: `ledger` holds the approvals not yet connected, pruned against
        // `pending`. An approved non-host client keeps its seat in the ledger so a request in the same tick sees it.
        public static void Respond(NetworkManager.ConnectionApprovalResponse response, ulong clientId, SeatLedger ledger,
            IEnumerable<ulong> connected, IEnumerable<ulong> pending, bool createPlayer)
        {
            Respond(response, clientId, ledger.Occupied(connected, pending), createPlayer);
            if (response.Approved && clientId != NetworkManager.ServerClientId) ledger.Reserve(clientId);
        }

        private void OnRequest(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            var createPlayer = _manager.NetworkConfig.PlayerPrefab != null;
            if (_occupiedSeats != null)
            {
                Respond(response, request.ClientNetworkId, _occupiedSeats(), createPlayer);
                return;
            }

            Respond(response, request.ClientNetworkId, _ledger, _manager.ConnectedClientsIds, _manager.PendingClients.Keys, createPlayer);
        }
    }
}

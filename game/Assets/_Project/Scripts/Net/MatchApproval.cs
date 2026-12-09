using System;
using System.Collections.Generic;
using Unity.Netcode;

namespace HexFall.Net
{
    // The server's connection approval: a client that asks for a seat in a full match is refused with
    // MatchCapacity.FullReason (the client reads it from NetworkManager.DisconnectReason). Netcode runs the callback
    // on a server or host only, but ConnectionApproval is part of the config hash a client sends, so the shipped
    // manager prefab enables it for both sides. NetworkManagerProvider installs this on every manager it makes
    // (dedicated server, the dev panel's host or server, and clients, which never invoke it).
    public sealed class MatchApproval
    {
        private readonly NetworkManager _manager;
        private readonly Func<int> _occupiedSeats;
        private readonly HashSet<ulong> _approved = new HashSet<ulong>();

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

        private void OnRequest(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            Respond(response, request.ClientNetworkId, OccupiedSeats(), _manager.NetworkConfig.PlayerPrefab != null);
            if (response.Approved && request.ClientNetworkId != NetworkManager.ServerClientId) _approved.Add(request.ClientNetworkId);
        }

        private int OccupiedSeats()
        {
            if (_occupiedSeats != null) return _occupiedSeats();
            // An approved client leaves the pending list once Netcode has added it to the connected ones.
            _approved.RemoveWhere(id => !_manager.PendingClients.ContainsKey(id));
            return MatchCapacity.Occupied(_manager.ConnectedClientsIds, _approved);
        }
    }
}

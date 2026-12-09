using System.Collections.Generic;

namespace HexFall.Net
{
    // The seats of a match as the server counts them (DD-027). A client approved a moment ago is not in Netcode's
    // connected list yet, so two requests handled in the same tick would both see the last free seat; the ledger
    // remembers the approved ids until Netcode has taken over. Pure logic: the caller feeds the ids the
    // NetworkManager reports (ConnectedClientsIds and the keys of PendingClients).
    public sealed class SeatLedger
    {
        private readonly HashSet<ulong> _approved = new HashSet<ulong>();

        // Seats in use: connected clients plus approved ones still waiting to connect. An approval whose client is no
        // longer pending (it connected, or dropped out before connecting) is released first, so a vanished client
        // frees its seat and a connected one is counted once, through `connected`.
        public int Occupied(IEnumerable<ulong> connected, IEnumerable<ulong> pending)
        {
            var stillPending = new HashSet<ulong>();
            if (pending != null) stillPending.UnionWith(pending);
            _approved.RemoveWhere(id => !stillPending.Contains(id));
            return MatchCapacity.Occupied(connected, _approved);
        }

        // Holds a seat for a client the server has just approved.
        public void Reserve(ulong clientId) => _approved.Add(clientId);
    }
}

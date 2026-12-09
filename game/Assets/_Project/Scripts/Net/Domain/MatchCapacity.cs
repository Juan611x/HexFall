using System.Collections.Generic;
using HexFall.Player;

namespace HexFall.Net
{
    // How many players a match holds (DD-027): one per wizard suit color, so no two wizards ever share one. The server
    // refuses a client beyond that with FullReason, which the refused client turns into a message for the lobby.
    // Pure logic.
    public static class MatchCapacity
    {
        public static readonly int MaxPlayers = WizardColorAssigner.MaxPlayers;

        // Sent to the refused client (NetworkManager.DisconnectReason); a stable code, not text for the player.
        public const string FullReason = "match-full";
        public const string FullMessage = "The match is full. Try again later.";

        public static bool HasRoom(int occupiedSeats) => occupiedSeats < MaxPlayers;

        // The seats in use: the clients connected plus the ones approved a moment ago that are not connected yet
        // (two requests handled in the same tick must not both see the last free seat). A client in both counts once.
        public static int Occupied(IEnumerable<ulong> connected, IEnumerable<ulong> approved)
        {
            var seats = new HashSet<ulong>();
            if (connected != null) seats.UnionWith(connected);
            if (approved != null) seats.UnionWith(approved);
            return seats.Count;
        }

        // What the player reads for a reason the server sent: the full-match code becomes its message, any other
        // reason is shown as it is.
        public static string MessageFor(string reason)
        {
            if (string.IsNullOrEmpty(reason)) return string.Empty;
            return reason.Trim() == FullReason ? FullMessage : reason;
        }
    }
}

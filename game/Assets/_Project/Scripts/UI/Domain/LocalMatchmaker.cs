using System;

namespace HexFall.UI
{
    // Matchmaker for a server the player already knows (local network or development): always the same ticket.
    public sealed class LocalMatchmaker : IMatchmaker
    {
        private readonly string _address;
        private readonly int _port;

        public LocalMatchmaker(string address, int port)
        {
            _address = address;
            _port = port;
        }

        // The server is known up front, so the answer is immediate: no search stays pending for Cancel to drop.
        public void FindMatch(PlayerSession player, Action<MatchResult> done) =>
            done(MatchResult.Ok(new MatchTicket(_address, _port)));

        public void Cancel()
        {
        }
    }
}

namespace HexFall.UI
{
    // Where a found match lives: the game server the client connects to.
    public sealed class MatchTicket
    {
        public MatchTicket(string address, int port)
        {
            Address = address;
            Port = port;
        }

        public string Address { get; }
        public int Port { get; }
    }

    public readonly struct MatchResult
    {
        private MatchResult(bool success, string error, MatchTicket ticket)
        {
            Success = success; Error = error; Ticket = ticket;
        }

        public bool Success { get; }
        public string Error { get; }
        public MatchTicket Ticket { get; }

        public static MatchResult Ok(MatchTicket ticket) => new MatchResult(true, null, ticket);
        public static MatchResult Fail(string error) => new MatchResult(false, error, null);
    }
}

namespace HexFall.UI
{
    // Where a found match lives: the game server the client connects to.
    public sealed class MatchTicket
    {
        public MatchTicket(string address, int port, bool secure = false, string path = MatchServerPath.Default)
        {
            Address = address;
            Port = port;
            Secure = secure;
            Path = MatchServerPath.OrDefault(path);
        }

        public string Address { get; }
        public int Port { get; }
        // True when the server is reached over TLS (wss), as through CloudFront; false for a plain LAN server (ws).
        public bool Secure { get; }
        // The WebSocket URL path the server listens on; always a valid path.
        public string Path { get; }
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

using HexFall.UI;

namespace HexFall.Net
{
    // How the client's transport must be set up to reach a ticket's server: always WebSockets, on the ticket's path,
    // encrypted (and the server certificate checked against its host name) only when the ticket is secure.
    // Free of Unity so the decision can be tested; NetworkMatchLauncher applies it to the UnityTransport.
    public sealed class ClientTransportPlan
    {
        private ClientTransportPlan(string address, ushort port, string webSocketPath, bool useEncryption)
        {
            Address = address;
            Port = port;
            WebSocketPath = webSocketPath;
            UseEncryption = useEncryption;
        }

        public string Address { get; }
        public ushort Port { get; }
        public string WebSocketPath { get; }
        public bool UseEncryption { get; }
        // The name the server certificate must match; null when there is no encryption.
        public string ServerCommonName => UseEncryption ? Address : null;

        // The ticket must already be valid (address, port 1..65535).
        public static ClientTransportPlan For(MatchTicket ticket) =>
            new ClientTransportPlan(ticket.Address, (ushort)ticket.Port, ticket.Path, ticket.Secure);
    }
}

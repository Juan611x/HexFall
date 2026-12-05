namespace HexFall.Net
{
    public enum ConnectionOutcome
    {
        None,
        // The connection never reached the server's approval: the player is still in the menu.
        ConnectFailed,
        // An approved connection ended: the player must be brought back to the menu.
        Lost,
        Cancelled,
    }

    // The life of one client connection from the menu, free of Netcode so it can be tested: it decides, from what
    // the transport reports and how long it took, whether the attempt failed, the match was lost or the player
    // cancelled. The first outcome wins. Approval is the point of no return: from then on the server is bringing
    // the client into the arena (the menu scene is unloaded on the way), so a cancel from the menu is ignored.
    public sealed class ConnectionAttempt
    {
        public const string UnreachableMessage = "Could not reach the match server.";
        public const string TimeoutMessage = "The match server did not answer in time.";
        public const string LostMessage = "Disconnected from the match server.";

        private readonly float _timeoutSeconds;
        private float _waited;

        public ConnectionAttempt(float timeoutSeconds) => _timeoutSeconds = timeoutSeconds;

        public bool IsApproved { get; private set; }
        public ConnectionOutcome Outcome { get; private set; }
        public string Message { get; private set; }

        public void Tick(float deltaSeconds)
        {
            if (Outcome != ConnectionOutcome.None || IsApproved) return;
            _waited += deltaSeconds;
            if (_waited >= _timeoutSeconds) End(ConnectionOutcome.ConnectFailed, TimeoutMessage);
        }

        public void OnApproved()
        {
            if (Outcome == ConnectionOutcome.None) IsApproved = true;
        }

        public void OnDisconnected(string reason)
        {
            if (IsApproved) End(ConnectionOutcome.Lost, string.IsNullOrEmpty(reason) ? LostMessage : reason);
            else End(ConnectionOutcome.ConnectFailed, string.IsNullOrEmpty(reason) ? UnreachableMessage : reason);
        }

        public void OnTransportFailure()
        {
            if (IsApproved) End(ConnectionOutcome.Lost, LostMessage);
            else End(ConnectionOutcome.ConnectFailed, UnreachableMessage);
        }

        public void Cancel()
        {
            if (!IsApproved) End(ConnectionOutcome.Cancelled, null);
        }

        private void End(ConnectionOutcome outcome, string message)
        {
            if (Outcome != ConnectionOutcome.None) return;
            Outcome = outcome;
            Message = message;
        }
    }
}

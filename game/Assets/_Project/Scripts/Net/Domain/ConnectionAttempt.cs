namespace HexFall.Net
{
    public enum ConnectionOutcome
    {
        None,
        // The connection failed or was lost before the match began (never approved, or the server went away while the
        // client waited in the lobby): the player is still in the menu, which shows the message.
        ConnectFailed,
        // The connection ended once the arena had started to load: the player must be brought back to the menu.
        Lost,
        Cancelled,
    }

    // The life of one client connection from the menu, free of Netcode so it can be tested: it decides, from what
    // the transport reports and how long it took, whether the attempt failed, the match was lost or the player
    // cancelled. The first outcome wins. Three stages:
    //  - Connecting: no answer yet; the timeout runs.
    //  - Approved: the server accepted the client, which now waits in the lobby for the match to fill. No timeout (it
    //    can take as long as it takes), the player can cancel, and losing the server is a failure the lobby shows.
    //  - In the match: the arena is loading over the menu. This is the point of no return: the menu scene is going
    //    away, so a cancel from it is ignored and a loss sends the player back to the menu with a notice.
    public sealed class ConnectionAttempt
    {
        public const string UnreachableMessage = "Could not reach the match server.";
        public const string TimeoutMessage = "The match server did not answer in time.";
        public const string LostMessage = "Disconnected from the match server.";
        public const string MatchFullMessage = MatchCapacity.FullMessage;

        private readonly float _timeoutSeconds;
        private float _waited;

        public ConnectionAttempt(float timeoutSeconds) => _timeoutSeconds = timeoutSeconds;

        public bool IsApproved { get; private set; }
        public bool InMatch { get; private set; }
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

        // The arena started to load on this client (the server moved it into the match). A client brought straight into
        // a running match never sat in the lobby, so this counts as approval too.
        public void OnArenaLoading()
        {
            if (Outcome != ConnectionOutcome.None) return;
            IsApproved = true;
            InMatch = true;
        }

        public void OnDisconnected(string reason)
        {
            // The server's reason (a refusal code such as "match full") becomes the text the player reads.
            var text = MatchCapacity.MessageFor(reason);
            if (InMatch) End(ConnectionOutcome.Lost, string.IsNullOrEmpty(text) ? LostMessage : text);
            else End(ConnectionOutcome.ConnectFailed, string.IsNullOrEmpty(text) ? (IsApproved ? LostMessage : UnreachableMessage) : text);
        }

        public void OnTransportFailure()
        {
            if (InMatch) End(ConnectionOutcome.Lost, LostMessage);
            else End(ConnectionOutcome.ConnectFailed, IsApproved ? LostMessage : UnreachableMessage);
        }

        public void Cancel()
        {
            if (!InMatch) End(ConnectionOutcome.Cancelled, null);
        }

        private void End(ConnectionOutcome outcome, string message)
        {
            if (Outcome != ConnectionOutcome.None) return;
            Outcome = outcome;
            Message = message;
        }
    }
}

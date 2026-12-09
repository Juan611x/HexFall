using System;

namespace HexFall.Net
{
    // The scenes of a match server: it waits in a small empty one and moves everyone into the arena when the match
    // starts (see MatchCoordinator). Their names are the ones in the build settings.
    public static class MatchScenes
    {
        public const string Arena = "NetworkSandbox";
        public const string Waiting = "MatchServer";
    }

    // Where the server's room is: Waiting in the waiting scene, Starting while the arena loads, Running in the arena,
    // Closing while the server goes back to the waiting scene.
    public enum MatchRoomState
    {
        Waiting,
        Starting,
        Running,
        Closing,
    }

    public enum MatchRoomStep
    {
        None,
        StartMatch,
        ReturnToWaiting,
    }

    // What a match server does with the people connected to it. Free of Unity so it can be tested.
    public static class MatchRoomRules
    {
        // The next move of the room: start the match once enough players are connected, and go back to waiting when
        // a running match has nobody left. A room that is moving between scenes waits for the move to finish.
        public static MatchRoomStep Next(MatchRoomState state, int connectedPlayers, int minimumPlayers)
        {
            switch (state)
            {
                case MatchRoomState.Waiting:
                    return connectedPlayers >= Math.Max(1, minimumPlayers) ? MatchRoomStep.StartMatch : MatchRoomStep.None;
                case MatchRoomState.Running:
                    return connectedPlayers <= 0 ? MatchRoomStep.ReturnToWaiting : MatchRoomStep.None;
                default:
                    return MatchRoomStep.None;
            }
        }

        // Whether a client that connects now is brought into the arena. In the waiting scene it is not: it keeps the
        // scene it is in (the menu) until the match starts.
        public static bool ClientsJoinArena(MatchRoomState state) => state == MatchRoomState.Starting || state == MatchRoomState.Running;
    }
}

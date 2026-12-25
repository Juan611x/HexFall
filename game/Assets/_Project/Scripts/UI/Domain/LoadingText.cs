namespace HexFall.UI
{
    // What the loading screen says for each destination.
    public readonly struct LoadingText
    {
        public const string WaitingForOthers = "Waiting for the other players…";

        // They repeat what the tutorial teaches.
        public static readonly string[] Tips =
        {
            "Perfect shield timing blocks all the damage; early or late blocks part of it.",
            "Earth stones are heavy and drop with distance: aim a little high.",
            "A full fire charge hits twice as hard.",
            "Low walls you vault over, high ones you pull yourself up.",
        };

        public LoadingText(string title, string status)
        {
            Title = title;
            Status = status;
        }

        public string Title { get; }
        public string Status { get; }

        public static LoadingText For(string scene) => scene switch
        {
            MenuBootstrap.TutorialScene => new LoadingText("Tutorial", "Preparing the courtyard…"),
            // Every way back lands in the lobby: the session travels with the player.
            MenuBootstrap.MenuScene => new LoadingText("Lobby", "Returning to the lobby…"),
            _ => new LoadingText("The Arena", "Opening the arena…"),
        };
    }
}

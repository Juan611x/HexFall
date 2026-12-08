namespace HexFall.UI
{
    // The URL path a match server accepts WebSocket connections on. The server compares it exactly, so the client's
    // path (config.json matchServer.path) and the server's -wsPath must be equal.
    //
    // A valid path is rooted ("/" first) and has no whitespace, query or fragment. Surrounding whitespace is trimmed.
    public static class MatchServerPath
    {
        public const string Default = "/";

        public static bool IsValid(string value)
        {
            var path = value?.Trim();
            if (string.IsNullOrEmpty(path) || path[0] != '/') return false;
            foreach (var c in path)
                if (char.IsWhiteSpace(c) || char.IsControl(c) || c == '?' || c == '#') return false;
            return true;
        }

        // The trimmed path when it is valid, the root otherwise.
        public static string OrDefault(string value) => IsValid(value) ? value.Trim() : Default;
    }
}

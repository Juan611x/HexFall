using System;
using System.IO;
using UnityEngine;

namespace HexFall.UI
{
    // Deployment settings the page serves as config.json next to index.html (see tools/deploy_webgl.py).
    public sealed class RuntimeConfig
    {
        public const string FileName = "config.json";
        public const string DefaultMatchServerAddress = "127.0.0.1";
        public const int DefaultMatchServerPort = 7777;

        [Serializable]
        private sealed class CognitoBody
        {
            public string userPoolId;
            public string clientId;
        }

        [Serializable]
        private sealed class MatchServerBody
        {
            public string address;
            public int port;
            public bool secure;
            public string path;
        }

        [Serializable]
        private sealed class Body
        {
            public string environment;
            public string region;
            public string apiBaseUrl;
            public string realtimeUrl;
            public CognitoBody cognito;
            public MatchServerBody matchServer;
        }

        public static readonly RuntimeConfig Empty = new RuntimeConfig(null);

        private RuntimeConfig(Body body)
        {
            Environment = Clean(body?.environment);
            Region = Clean(body?.region);
            ApiBaseUrl = Clean(body?.apiBaseUrl);
            RealtimeUrl = Clean(body?.realtimeUrl);
            CognitoUserPoolId = Clean(body?.cognito?.userPoolId);
            CognitoClientId = Clean(body?.cognito?.clientId);
            var address = Clean(body?.matchServer?.address);
            var port = body?.matchServer?.port ?? 0;
            MatchServerAddress = address.Length > 0 ? address : DefaultMatchServerAddress;
            MatchServerPort = port >= 1 && port <= 65535 ? port : DefaultMatchServerPort;
            MatchServerSecure = body?.matchServer?.secure ?? false;
            MatchServerPath = UI.MatchServerPath.OrDefault(body?.matchServer?.path);
        }

        public string Environment { get; }
        public string Region { get; }
        public string ApiBaseUrl { get; }
        public string RealtimeUrl { get; }
        public string CognitoUserPoolId { get; }
        public string CognitoClientId { get; }
        // Where the local matchmaker sends players; absent or invalid values fall back to a server on this machine.
        public string MatchServerAddress { get; }
        public int MatchServerPort { get; }
        // Whether the server is reached over wss (behind CloudFront) and the URL path it listens on; an old config is plain on "/".
        public bool MatchServerSecure { get; }
        public string MatchServerPath { get; }

        public bool HasCognito =>
            Region.Length > 0 && CognitoUserPoolId.Length > 0 && CognitoClientId.Length > 0;

        // Missing or malformed JSON yields the empty config, so the game falls back to the fake services.
        public static RuntimeConfig Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return Empty;
            try
            {
                return new RuntimeConfig(JsonUtility.FromJson<Body>(json));
            }
            catch (ArgumentException)
            {
                return Empty;
            }
        }

        // config.json lives next to the page: drop the page file, query and fragment from its URL.
        public static string UrlFor(string pageUrl)
        {
            if (string.IsNullOrEmpty(pageUrl)) return FileName;

            var end = pageUrl.IndexOfAny(new[] { '?', '#' });
            var path = end >= 0 ? pageUrl.Substring(0, end) : pageUrl;
            var schemeEnd = path.IndexOf("://", StringComparison.Ordinal);
            var lastSlash = path.LastIndexOf('/');
            if (lastSlash < 0 || (schemeEnd >= 0 && lastSlash <= schemeEnd + 2)) return path + "/" + FileName;
            return path.Substring(0, lastSlash + 1) + FileName;
        }

        // Standalone builds keep config.json beside the executable, the Editor in the project root:
        // both are the parent of Application.dataPath (`<exe>_Data` or `<project>/Assets`).
        public static string LocalPathFor(string dataPath)
        {
            if (string.IsNullOrEmpty(dataPath)) return null;
            var parent = Path.GetDirectoryName(dataPath);
            return string.IsNullOrEmpty(parent) ? null : Path.Combine(parent, FileName);
        }

        private static string Clean(string value) => value?.Trim() ?? string.Empty;
    }
}

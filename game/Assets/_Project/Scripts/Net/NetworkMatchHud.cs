using System.Collections.Generic;
using HexFall.Player.Server;
using Unity.Netcode;
using UnityEngine;

namespace HexFall.Net
{
    // The match panel of the player in front of the screen, made by its NetworkScore (dev style, like the sandbox
    // panel: OnGUI, no assets). Top right: your kills and deaths, the standings of everyone spawned (ScoreBoard
    // order) and the last eliminations; bottom centre: a notice while you are dead. No timer or match end here
    // (the match lifecycle owns those).
    public sealed class NetworkMatchHud : MonoBehaviour
    {
        private const int FeedLines = 5;
        private const float FeedSeconds = 8f;
        private const float PanelWidth = 300f;

        private readonly List<(string Text, float Until)> _feed = new List<(string, float)>();
        private readonly List<ScoreEntry> _standings = new List<ScoreEntry>();
        private NetworkScore _local;
        private GUIStyle _label;
        private GUIStyle _notice;

        public static NetworkMatchHud Create(NetworkScore local)
        {
            var go = new GameObject("MatchHud");
            var hud = go.AddComponent<NetworkMatchHud>();
            hud._local = local;
            return hud;
        }

        private void OnEnable() => NetworkScore.EliminationShown += OnElimination;

        private void OnDisable() => NetworkScore.EliminationShown -= OnElimination;

        private void OnElimination(ulong attackerClient, ulong victimClient, ushort spell)
        {
            var manager = NetworkManager.Singleton;
            var localClient = manager != null ? manager.LocalClientId : ulong.MaxValue - 1;
            _feed.Add((MatchText.Elimination(attackerClient, victimClient, localClient), Time.unscaledTime + FeedSeconds));
            if (_feed.Count > FeedLines) _feed.RemoveAt(0);
        }

        private void OnGUI()
        {
            if (_local == null) return;
            EnsureStyles();
            var left = Screen.width - PanelWidth - 10f;
            var line = _label.fontSize * 1.5f;
            var y = 10f;

            GUI.Label(new Rect(left, y, PanelWidth, line), $"Kills {_local.Kills}   Deaths {_local.Deaths}", _label);
            y += line * 1.4f;

            _standings.Clear();
            foreach (var score in NetworkScore.Spawned)
                if (score != null && score.IsSpawned) _standings.Add(new ScoreEntry(score.OwnerClientId, score.Kills, score.Deaths));
            ScoreBoard.Sort(_standings);
            for (var i = 0; i < _standings.Count; i++)
            {
                var entry = _standings[i];
                GUI.Label(new Rect(left, y, PanelWidth, line),
                    MatchText.Standing(i + 1, entry.PlayerId, entry.Kills, entry.Deaths, entry.PlayerId == _local.OwnerClientId), _label);
                y += line;
            }

            y += line * 0.5f;
            _feed.RemoveAll(item => item.Until < Time.unscaledTime);
            foreach (var item in _feed)
            {
                GUI.Label(new Rect(left, y, PanelWidth, line), item.Text, _label);
                y += line;
            }

            if (!_local.IsAlive)
                GUI.Label(new Rect(0f, Screen.height * 0.7f, Screen.width, _notice.fontSize * 2f), "ELIMINATED - respawning...", _notice);
        }

        private void EnsureStyles()
        {
            if (_label != null) return;
            _label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(12, Screen.height / 45), alignment = TextAnchor.UpperLeft };
            _notice = new GUIStyle(_label) { fontSize = Mathf.Max(18, Screen.height / 24), alignment = TextAnchor.MiddleCenter };
        }
    }
}

using System.Collections.Generic;
using HexFall.Player.Server;
using HexFall.UI;
using UnityEngine;

namespace HexFall.Net
{
    // The networked game's side of the match HUD, made by the NetworkScore of the player in front of the screen.
    // It feeds the shared Hud prefab's MatchHud (kill feed, TAB scoreboard, hint, eliminated notice) with what the
    // network replicates: eliminations as they are announced, the standings of everyone spawned while the
    // scoreboard is open, and whether the local player is alive. The drawing and the rules are MatchHud's; this
    // only translates network objects into names, glyphs and numbers (and the waiting room's player count). No timer or match end here (T8).
    public sealed class NetworkMatchHud : MonoBehaviour
    {
        private const int HudSearchEveryFrames = 10;

        private readonly List<ScoreInput> _standings = new List<ScoreInput>();
        private NetworkScore _local;
        private MatchHud _hud;
        private MatchHudPresenter _bound;
        private int _searchIn;
        private bool _aliveSent = true;
        private (bool Waiting, int Players, int Required) _waitingSent;

        public static NetworkMatchHud Create(NetworkScore local)
        {
            var go = new GameObject("MatchHud");
            var hud = go.AddComponent<NetworkMatchHud>();
            hud._local = local;
            return hud;
        }

        private void OnEnable() => NetworkScore.EliminationShown += OnElimination;

        private void OnDisable()
        {
            NetworkScore.EliminationShown -= OnElimination;
            Unbind();
        }

        private void Update()
        {
            if (_local == null) return;
            var presenter = Presenter();
            if (presenter == null) return;
            if (presenter != _bound)
            {
                _bound = presenter;
                _aliveSent = true;
                presenter.SetMatchActive(true);
                presenter.SetLocalAlive(true);
                _waitingSent = (false, 0, 0);
            }
            SendWaiting(presenter);
            var alive = _local.IsAlive;
            if (alive != _aliveSent)
            {
                _aliveSent = alive;
                presenter.SetLocalAlive(alive);
            }
            if (presenter.WantsStandings) presenter.SetStandings(CollectStandings());
        }

        // The HUD can load after the player (or reload): look for it every so often until it is there.
        private MatchHudPresenter Presenter()
        {
            if (_hud == null)
            {
                if (--_searchIn > 0) return null;
                _searchIn = HudSearchEveryFrames;
                _hud = FindFirstObjectByType<MatchHud>();
            }
            return _hud != null ? _hud.Presenter : null;
        }

        // The waiting room's line: shown while the match hub says the match has not started.
        private void SendWaiting(MatchHudPresenter presenter)
        {
            var state = NetworkMatchState.Current;
            var waiting = state != null && state.Phase == MatchPhase.Waiting;
            var now = (waiting, waiting ? state.Players : 0, waiting ? state.MinimumPlayers : 0);
            if (now == _waitingSent) return;
            _waitingSent = now;
            presenter.SetWaiting(now.waiting, now.Item2, now.Item3);
        }

        private void Unbind()
        {
            if (_bound != null)
            {
                _bound.SetWaiting(false, 0, 0);
                _bound.SetMatchActive(false);
                _bound.SetLocalAlive(true);
            }
            _bound = null;
            _hud = null;
        }

        private IReadOnlyList<ScoreInput> CollectStandings()
        {
            _standings.Clear();
            foreach (var score in NetworkScore.Spawned)
                if (score != null && score.IsSpawned)
                    _standings.Add(new ScoreInput(NameOf(score), score.Kills, score.Deaths, score == _local));
            return _standings;
        }

        private void OnElimination(NetworkScore attacker, NetworkScore victim, ushort spell)
        {
            if (_bound == null || victim == null) return;
            var now = Time.unscaledTime;
            var victimName = NameOf(victim);
            var victimIsLocal = victim == _local;
            if (attacker == null || attacker == victim)
                _bound.Fall(victimName, victimIsLocal, now);
            else
                _bound.Kill(NameOf(attacker), attacker == _local, GlyphOf(attacker, spell), victimName, victimIsLocal, now);
        }

        private static string NameOf(NetworkScore score)
        {
            var name = score.GetComponent<NetworkPlayerName>();
            return name != null ? name.Display : PlayerNames.DefaultFor(score.OwnerClientId);
        }

        // The glyph of the spell the attacker killed with; null when it is unknown (the feed then shows the skull).
        private static Texture2D GlyphOf(NetworkScore attacker, ushort spell)
        {
            var combat = attacker.GetComponent<NetworkCombat>();
            if (combat == null || combat.Registry == null) return null;
            return combat.Registry.TryGet(new SpellId(spell), out var definition) ? definition.HudGlyph : null;
        }
    }
}

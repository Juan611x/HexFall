using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace HexFall.UI
{
    // The match part of the shared Hud prefab: the kill feed (top left), the standings shown while TAB is held,
    // the "Hold TAB" hint and the eliminated notice. It stays idle (nothing visible) until a game that has a
    // match (the networked one) switches it on; the offline sandbox never does. A thin MonoBehaviour: the rules
    // live in MatchHudPresenter, the drawing in MatchHudView.
    [RequireComponent(typeof(UIDocument))]
    public sealed class MatchHud : MonoBehaviour
    {
        [Tooltip("Shown for a self or environment elimination, and for a kill whose spell has no glyph.")]
        [SerializeField] private Texture2D skull;
        [Tooltip("Lines kept in the kill feed.")]
        [SerializeField] private int maxLines = 5;
        [Tooltip("Seconds a kill feed line stays.")]
        [SerializeField] private float lineSeconds = 6f;

        private MatchHudPresenter _presenter;

        public Texture2D Skull => skull;

        public MatchHudPresenter Presenter => _presenter;

        public bool WantsStandings => _presenter != null && _presenter.WantsStandings;

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            var settings = new KillFeedSettings { MaxLines = maxLines, LifetimeSeconds = lineSeconds };
            _presenter = new MatchHudPresenter(new MatchHudView(root), skull, settings);
        }

        private void OnDisable() => _presenter = null;

        private void Update() => _presenter?.Tick(Time.unscaledTime);

        public void ShowKill(string killer, bool killerIsLocal, Texture2D spellGlyph, string victim, bool victimIsLocal) =>
            _presenter?.Kill(killer, killerIsLocal, spellGlyph, victim, victimIsLocal, Time.unscaledTime);

        public void ShowFall(string victim, bool victimIsLocal) => _presenter?.Fall(victim, victimIsLocal, Time.unscaledTime);

        public void SetMatchActive(bool active) => _presenter?.SetMatchActive(active);

        public void SetWaiting(bool waiting, int players, int required) => _presenter?.SetWaiting(waiting, players, required);

        public void SetLocalAlive(bool alive) => _presenter?.SetLocalAlive(alive);

        public void SetScoreboardHeld(bool held) => _presenter?.SetScoreboardHeld(held);

        public void SetStandings(IReadOnlyList<ScoreInput> standings) => _presenter?.SetStandings(standings);
    }
}

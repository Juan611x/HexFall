using System;
using System.Collections.Generic;
using UnityEngine;

namespace HexFall.UI
{
    // Tunable numbers of the kill feed.
    public sealed class KillFeedSettings
    {
        // Lines kept on screen; the oldest goes when a new one arrives.
        public int MaxLines = 5;

        // How long a line stays before it is gone.
        public float LifetimeSeconds = 6f;

        // The last part of a line's life, during which it fades out.
        public float FadeSeconds = 1f;

        // Opacity by position, newest first: older lines are dimmer. Positions past the end use the last step.
        public float[] PositionOpacity = { 1f, 0.85f, 0.7f, 0.55f, 0.4f };

        public float OpacityAt(int index) =>
            PositionOpacity == null || PositionOpacity.Length == 0
                ? 1f
                : PositionOpacity[Mathf.Clamp(index, 0, PositionOpacity.Length - 1)];
    }

    // One elimination as the feed shows it: <killer> <glyph> <victim>, or the skull and the victim alone when
    // nobody (the player itself or the environment) is behind it. Names and glyph are decided by the caller.
    public readonly struct KillFeedEntry
    {
        public readonly string Killer;
        public readonly bool KillerIsLocal;
        public readonly Texture2D Glyph;
        public readonly string Victim;
        public readonly bool VictimIsLocal;

        public KillFeedEntry(string killer, bool killerIsLocal, Texture2D glyph, string victim, bool victimIsLocal)
        {
            Killer = killer;
            KillerIsLocal = killerIsLocal && !string.IsNullOrEmpty(killer);
            Glyph = glyph;
            Victim = victim;
            VictimIsLocal = victimIsLocal;
        }

        public bool HasKiller => !string.IsNullOrEmpty(Killer);

        // A line that involves the local player gets the warm highlight.
        public bool InvolvesLocal => KillerIsLocal || VictimIsLocal;

        // A kill by another player; `fallback` (the skull) stands in when the spell has no glyph.
        public static KillFeedEntry Kill(string killer, bool killerIsLocal, Texture2D spellGlyph, string victim, bool victimIsLocal, Texture2D fallback) =>
            new KillFeedEntry(killer, killerIsLocal, spellGlyph != null ? spellGlyph : fallback, victim, victimIsLocal);

        // A self or environment elimination: the skull and the victim only.
        public static KillFeedEntry Fall(string victim, bool victimIsLocal, Texture2D skull) =>
            new KillFeedEntry(null, false, skull, victim, victimIsLocal);
    }

    public readonly struct KillFeedLine
    {
        public readonly KillFeedEntry Entry;
        public readonly float Opacity;

        public KillFeedLine(KillFeedEntry entry, float opacity)
        {
            Entry = entry;
            Opacity = opacity;
        }
    }

    // The lines of the feed over time: newest on top, capped, expiring, dimmer with age. Pure logic, the clock is
    // passed in.
    public sealed class KillFeedModel
    {
        private readonly KillFeedSettings _settings;
        private readonly List<(KillFeedEntry Entry, float Born)> _items = new List<(KillFeedEntry, float)>();
        private readonly List<KillFeedLine> _lines = new List<KillFeedLine>();

        public KillFeedModel(KillFeedSettings settings) => _settings = settings ?? throw new ArgumentNullException(nameof(settings));

        // Changes whenever a line is added or removed.
        public int Version { get; private set; }

        public int Count => _items.Count;

        public void Add(KillFeedEntry entry, float now)
        {
            _items.Add((entry, now));
            while (_items.Count > Mathf.Max(1, _settings.MaxLines)) _items.RemoveAt(0);
            Version++;
        }

        // Drops the lines whose time is up; true when any went.
        public bool Prune(float now)
        {
            var removed = _items.RemoveAll(item => now - item.Born >= _settings.LifetimeSeconds) > 0;
            if (removed) Version++;
            return removed;
        }

        // True while any line is in the fade-out part of its life (its opacity changes every frame).
        public bool IsFading(float now)
        {
            foreach (var item in _items)
                if (_settings.LifetimeSeconds - (now - item.Born) < _settings.FadeSeconds) return true;
            return false;
        }

        // The visible lines, newest first. The list is reused: copy it to keep it.
        public IReadOnlyList<KillFeedLine> Lines(float now)
        {
            _lines.Clear();
            for (var i = _items.Count - 1; i >= 0; i--)
            {
                var item = _items[i];
                var remaining = _settings.LifetimeSeconds - (now - item.Born);
                if (remaining <= 0f) continue;
                var fade = _settings.FadeSeconds <= 0f ? 1f : Mathf.Clamp01(remaining / _settings.FadeSeconds);
                _lines.Add(new KillFeedLine(item.Entry, _settings.OpacityAt(_lines.Count) * fade));
            }
            return _lines;
        }
    }
}

using System;
using HexFall.Player;

namespace HexFall.Tutorial.Translators
{
    // Turns spell hits the local player lands on a training dummy into "dummy_hit:<id>" tutorial signals,
    // where <id> is the stable SpellDefinition.Id. Hits from anyone else (a dummy shooter, another caster)
    // and hits without a spell or spell id raise nothing. Dispose unsubscribes from the static feed.
    public sealed class DummyHitTutorialTranslator : IDisposable
    {
        public const string DummyHitPrefix = "dummy_hit:";

        private readonly UnityEngine.GameObject _localPlayer;
        private readonly ITutorialSignalSink _sink;
        private bool _disposed;

        public DummyHitTutorialTranslator(UnityEngine.GameObject localPlayer, ITutorialSignalSink sink)
        {
            _localPlayer = localPlayer != null ? localPlayer : throw new ArgumentNullException(nameof(localPlayer));
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            DummyHitFeed.Hit += OnHit;
        }

        // The signal id for hitting a dummy with the spell with this stable id, so steps are authored consistently.
        public static string HitSignalId(string spellId) => DummyHitPrefix + spellId;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            DummyHitFeed.Hit -= OnHit;
        }

        private void OnHit(HitInfo hit)
        {
            if (_disposed || hit.Spell == null || string.IsNullOrEmpty(hit.Spell.Id)) return;
            if (hit.Source == null || !OwnerFilter.Owns(_localPlayer, hit.Source.transform)) return;
            _sink.Raise(new TutorialSignal(HitSignalId(hit.Spell.Id)));
        }
    }
}

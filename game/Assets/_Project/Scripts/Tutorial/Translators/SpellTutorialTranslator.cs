using System;
using HexFall.Player;

namespace HexFall.Tutorial.Translators
{
    // Turns the local player's held-spell changes (a pickup or loadout swap) into "spell_pickup:<id>"
    // tutorial signals, where <id> is the stable SpellDefinition.Id, never the display name. A spell with
    // no id raises nothing. Meant for the local player's own IHeldSpellSource only, so other players'
    // pickups never advance the tutorial.
    public sealed class SpellTutorialTranslator : IDisposable
    {
        public const string SpellPickupPrefix = "spell_pickup:";

        private readonly IHeldSpellSource _source;
        private readonly ITutorialSignalSink _sink;
        private bool _disposed;

        public SpellTutorialTranslator(IHeldSpellSource source, ITutorialSignalSink sink)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _source.SpellChanged += OnSpellChanged;
        }

        // The signal id for picking up the spell with this stable id, so steps are authored consistently.
        public static string PickupSignalId(string spellId) => SpellPickupPrefix + spellId;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _source.SpellChanged -= OnSpellChanged;
        }

        private void OnSpellChanged(Player.Spells.SpellDefinition spell)
        {
            if (_disposed || spell == null || string.IsNullOrEmpty(spell.Id)) return;
            _sink.Raise(new TutorialSignal(PickupSignalId(spell.Id)));
        }
    }
}

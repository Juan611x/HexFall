using System;
using HexFall.Player;
using HexFall.Player.Locomotion;

namespace HexFall.Tutorial.Translators
{
    // Every tutorial translator for the local player, created and disposed together: locomotion (Tick feeds
    // "move"), held-spell pickups, dummy hits and vitals. Two of them listen to static feeds, so the owner must
    // call Dispose from a lifecycle hook (OnDisable) or they keep raising into a sink that no longer exists.
    public sealed class TutorialTranslatorSet : IDisposable
    {
        private readonly LocomotionTutorialTranslator _locomotion;
        private readonly SpellTutorialTranslator _spells;
        private readonly DummyHitTutorialTranslator _dummyHits;
        private readonly VitalsTutorialTranslator _vitals;
        private bool _disposed;

        public TutorialTranslatorSet(
            LocomotionMachine machine,
            UnityEngine.GameObject localPlayer,
            IHeldSpellSource spellSource,
            ITutorialSignalSink sink)
        {
            // Checked up front so a bad argument never leaves a translator subscribed to a static feed.
            if (machine == null) throw new ArgumentNullException(nameof(machine));
            if (localPlayer == null) throw new ArgumentNullException(nameof(localPlayer));
            if (spellSource == null) throw new ArgumentNullException(nameof(spellSource));
            if (sink == null) throw new ArgumentNullException(nameof(sink));

            _locomotion = new LocomotionTutorialTranslator(machine, sink);
            _spells = new SpellTutorialTranslator(spellSource, sink);
            _dummyHits = new DummyHitTutorialTranslator(localPlayer, sink);
            _vitals = new VitalsTutorialTranslator(localPlayer, sink);
        }

        // Call once per frame with the elapsed time.
        public void Tick(float deltaSeconds)
        {
            if (_disposed) return;
            _locomotion.Tick(deltaSeconds);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _locomotion.Dispose();
            _spells.Dispose();
            _dummyHits.Dispose();
            _vitals.Dispose();
        }
    }
}

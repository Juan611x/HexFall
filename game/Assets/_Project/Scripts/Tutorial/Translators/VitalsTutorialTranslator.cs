using System;
using HexFall.Player;
using HexFall.Player.Server;

namespace HexFall.Tutorial.Translators
{
    // Turns the local player's vitals facts into tutorial signals: "heal" and "shield_refill" when they collect
    // a potion or shield refill that actually gave something (PickupFeed reports only those, offline), and
    // "shield_block" when a hit they take is absorbed by the shield, partially or perfectly. LocalDamageFeed only
    // ever reports the local player's own damage, so it needs no ownership filter; pickups arrive from any
    // collector and are filtered with OwnerFilter. Dispose unsubscribes from both static feeds.
    public sealed class VitalsTutorialTranslator : IDisposable
    {
        public const string HealSignal = "heal";
        public const string ShieldRefillSignal = "shield_refill";
        public const string ShieldBlockSignal = "shield_block";

        private readonly UnityEngine.GameObject _localPlayer;
        private readonly ITutorialSignalSink _sink;
        private bool _disposed;

        public VitalsTutorialTranslator(UnityEngine.GameObject localPlayer, ITutorialSignalSink sink)
        {
            _localPlayer = localPlayer != null ? localPlayer : throw new ArgumentNullException(nameof(localPlayer));
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            PickupFeed.Collected += OnCollected;
            LocalDamageFeed.Received += OnDamage;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            PickupFeed.Collected -= OnCollected;
            LocalDamageFeed.Received -= OnDamage;
        }

        private void OnCollected(PickupKind kind, UnityEngine.GameObject collector)
        {
            if (_disposed || collector == null || !OwnerFilter.Owns(_localPlayer, collector.transform)) return;
            if (kind == PickupKind.Heal) _sink.Raise(new TutorialSignal(HealSignal));
            else if (kind == PickupKind.ShieldRefill) _sink.Raise(new TutorialSignal(ShieldRefillSignal));
        }

        private void OnDamage(LocalDamage damage)
        {
            if (_disposed || damage.Grade == ParryGrade.None) return;
            _sink.Raise(new TutorialSignal(ShieldBlockSignal));
        }
    }
}

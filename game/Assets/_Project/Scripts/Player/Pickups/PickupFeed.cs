using System;
using HexFall.Player.Server;
using UnityEngine;

namespace HexFall.Player
{
    // Where an offline pickup announces that a collector took it and got something from it (a potion at full
    // health, or a refill at full shield, is refused and not reported). Networked pickups are decided by the
    // server and do not report here. Any collector arrives, so listeners decide whose pickups count.
    public static class PickupFeed
    {
        public static event Action<PickupKind, GameObject> Collected;

        public static void Report(PickupKind kind, GameObject collector) => Collected?.Invoke(kind, collector);
    }
}

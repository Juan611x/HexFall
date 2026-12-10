using System;

namespace HexFall.Player
{
    // Where the local player's damage is announced, once per hit and only on the copy the human controls
    // (offline: the one player; online: the owner, from the server-confirmed hit). Remote players and training
    // dummies never report here, so presentation can react without checking who was hit.
    public static class LocalDamageFeed
    {
        public static event Action<LocalDamage> Received;

        public static void Report(LocalDamage damage) => Received?.Invoke(damage);
    }
}

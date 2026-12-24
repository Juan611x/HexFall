using System;
using UnityEngine;

namespace HexFall.UI
{
    // Whether the local player's input is held back (a menu is open). The game never pauses, and respawn
    // and focus changes re-enable components and lock the cursor, so disabling them once would be undone:
    // the gate is read where the input is consumed instead.
    public static class LocalInputGate
    {
        public static bool Blocked { get; private set; }

        public static event Action<bool> BlockedChanged;

        public static void SetBlocked(bool blocked)
        {
            if (Blocked == blocked) return;
            Blocked = blocked;
            BlockedChanged?.Invoke(blocked);
        }

        // Runs on every play session, because statics survive it when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset()
        {
            Blocked = false;
            BlockedChanged = null;
        }
    }
}

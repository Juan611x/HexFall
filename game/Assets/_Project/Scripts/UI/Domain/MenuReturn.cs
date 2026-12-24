using UnityEngine;

namespace HexFall.UI
{
    // Hands the player back to the menu after another scene. The menu scene is reloaded, so the signed-in session
    // (guests are never restored by the auth service) and a one-shot notice travel through this static; the menu
    // consumes them once. A match sets it on the way out (with a notice only when the connection was lost, none
    // when the player left), and the menu sets it, with no notice, on the way into the tutorial.
    public static class MenuReturn
    {
        private static PlayerSession _session;
        private static string _notice;

        public static void Set(PlayerSession session, string notice)
        {
            _session = session;
            _notice = notice;
        }

        // True when a session was waiting; it and the notice are then forgotten.
        public static bool TryTake(out PlayerSession session, out string notice)
        {
            session = _session;
            notice = _notice;
            Clear();
            return session != null;
        }

        // Also runs on every play session, because statics survive it when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            _session = null;
            _notice = null;
        }
    }
}

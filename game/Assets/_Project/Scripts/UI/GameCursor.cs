using System;
using UnityEngine;

namespace HexFall.UI
{
    // The one writer of the hardware cursor, so what the game wants is known apart from what the screen has: a
    // browser drops the pointer lock by itself and can refuse a new one.
    public static class GameCursor
    {
        // Replaced by tests: the Editor does not lock the cursor outside play mode.
        internal static Action<bool> Write = WriteHardware;
        internal static Func<bool> ReadLocked = ReadHardware;

        public static bool Wanted { get; private set; }

        public static bool IsLocked => ReadLocked();

        public static void Request(bool locked)
        {
            Wanted = locked;
            Write(locked);
        }

        // Runs on every play session, because statics survive it when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset()
        {
            Wanted = false;
            Write = WriteHardware;
            ReadLocked = ReadHardware;
        }

        private static void WriteHardware(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private static bool ReadHardware() => Cursor.lockState == CursorLockMode.Locked;
    }
}

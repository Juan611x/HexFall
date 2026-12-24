using System;
using UnityEngine;

namespace HexFall.UI
{
    // Gives the cursor back to whoever leaves a game for the menu (the game holds it locked).
    public static class CursorRelease
    {
        // Replaced by tests: the Editor does not lock or free the cursor outside play mode.
        public static Action Free = FreeCursor;

        private static void FreeCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}

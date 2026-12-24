using UnityEngine;

namespace HexFall.UI
{
    // Screen.fullScreen covers standalone and WebGL. A browser only grants it on a user gesture, so it is asked
    // for from the click itself.
    public sealed class ScreenFullscreen : IFullscreen
    {
        public bool IsFullscreen => Screen.fullScreen;

        public void SetFullscreen(bool fullscreen) => Screen.fullScreen = fullscreen;
    }
}

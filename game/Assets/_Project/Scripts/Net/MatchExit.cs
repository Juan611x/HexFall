using HexFall.UI;
using Unity.Netcode;
using UnityEngine;

namespace HexFall.Net
{
    // The arena's IGameExit. It leaves through the live MatchConnection, which keeps the player signed in.
    public sealed class MatchExit : MonoBehaviour, IGameExit
    {
        // The connection is destroyed on the way out, so a second ask would otherwise look like a matchless arena.
        private bool _left;

        public void ReturnToLobby()
        {
            if (_left) return;
            _left = true;

            var connection = FindAnyObjectByType<MatchConnection>();
            if (connection != null)
            {
                connection.Leave();
                return;
            }

            // An arena started directly in the Editor: no menu launched it, so there is no session to hand back.
            var manager = NetworkManager.Singleton;
            if (manager != null && manager.IsListening) manager.Shutdown();
            CursorRelease.ForMenu();
            MatchConnection.LoadMenu(MatchConnection.MenuScene);
        }
    }
}

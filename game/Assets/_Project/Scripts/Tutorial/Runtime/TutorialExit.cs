using System;
using HexFall.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HexFall.Tutorial.Runtime
{
    // The tutorial's IGameExit. The tutorial is offline and the menu stored the session before loading it, so
    // leaving only has to load the menu.
    public sealed class TutorialExit : MonoBehaviour, IGameExit
    {
        // Loads the menu scene; replaced by tests, which must not leave the test scene.
        internal Action<string> LoadMenu = name => SceneManager.LoadScene(name);

        private bool _left;

        public void ReturnToLobby()
        {
            if (_left) return;
            _left = true;
            CursorRelease.ForMenu();
            LoadMenu(MenuBootstrap.MenuScene);
        }
    }
}

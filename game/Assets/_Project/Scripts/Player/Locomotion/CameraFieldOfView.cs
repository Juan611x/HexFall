using HexFall.UI;
using Unity.Cinemachine;
using UnityEngine;

namespace HexFall.Player.Locomotion
{
    // Gives the gameplay camera the player's field of view, live. It sits on the follow camera prefab only, so
    // the menu camera keeps its own framing.
    [RequireComponent(typeof(CinemachineCamera))]
    public sealed class CameraFieldOfView : MonoBehaviour
    {
        private DisplaySettings _display;

        private void OnEnable()
        {
            _display = GameSettings.Display;
            _display.Changed += Apply;
            Apply();
        }

        private void OnDisable()
        {
            if (_display == null) return;
            _display.Changed -= Apply;
            _display = null;
        }

        private void Apply()
        {
            var target = GetComponent<CinemachineCamera>();
            target.Lens.FieldOfView = _display.FieldOfView;
        }
    }
}

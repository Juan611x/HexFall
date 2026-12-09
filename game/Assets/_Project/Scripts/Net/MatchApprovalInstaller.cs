using Unity.Netcode;
using UnityEngine;

namespace HexFall.Net
{
    // Sits on the NetworkManager prefab, which enables connection approval and so needs the callback: installing
    // it from the prefab's own Awake means every way the manager comes to life (NetworkManagerProvider, a scene
    // instance, a test) gets the seat rule, with no creation path to forget.
    [RequireComponent(typeof(NetworkManager))]
    [DefaultExecutionOrder(-1000)]
    public sealed class MatchApprovalInstaller : MonoBehaviour
    {
        private void Awake() => MatchApproval.Install(GetComponent<NetworkManager>());
    }
}

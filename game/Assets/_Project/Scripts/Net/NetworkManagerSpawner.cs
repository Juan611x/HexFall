using UnityEngine;

namespace HexFall.Net
{
    // Lives in the arena scene. When the scene is opened on its own (the editor sandbox, a dedicated server) nobody
    // has made a NetworkManager yet, so one is made from the prefab. When a client from the menu is brought into the
    // scene it already has one (see NetworkManagerProvider) and this does nothing.
    [DefaultExecutionOrder(-1000)]
    public sealed class NetworkManagerSpawner : MonoBehaviour
    {
        [SerializeField] private GameObject networkManagerPrefab;

        private void Awake() => NetworkManagerProvider.Ensure(networkManagerPrefab);
    }
}

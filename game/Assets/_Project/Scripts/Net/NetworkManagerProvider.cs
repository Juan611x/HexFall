using Unity.Netcode;
using UnityEngine;

namespace HexFall.Net
{
    // The one place that decides whether a NetworkManager has to be created. Netcode keeps the first NetworkManager
    // as its singleton and moves it to DontDestroyOnLoad on its own (NetworkManager.OnEnable), so a second one in a
    // scene that is loaded later would sit there as a useless duplicate. Every scene that needs a manager
    // therefore asks here: an existing one wins, otherwise the prefab is instantiated.
    public static class NetworkManagerProvider
    {
        // Null when there is no manager and no prefab to make one from.
        public static NetworkManager Ensure(GameObject prefab)
        {
            var existing = NetworkManager.Singleton;
            if (existing != null) return existing;
            if (prefab == null) return null;
            var instance = Object.Instantiate(prefab);
            instance.name = prefab.name;
            // The seat limit (DD-027) is installed by the MatchApprovalInstaller on the prefab itself.
            return instance.GetComponent<NetworkManager>();
        }
    }
}

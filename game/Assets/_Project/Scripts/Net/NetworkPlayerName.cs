using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HexFall.Net
{
    // The display name of one networked wizard, shown by the kill feed and the scoreboard.
    //  - The owner sends the name it wants once when it spawns (SubmitNameRpc, owner-only, a FixedString32Bytes).
    //  - The server cleans it (PlayerNames: wizard-name rule, default "Wizard <n>", numbered when taken), writes
    //    it, and everyone reads it (NetworkVariable<FixedString32Bytes>, written once, so it costs a few bytes).
    //  - Until the owner's request arrives the server has already given a default, so a name is never empty.
    // Only the first request counts: a name cannot be changed later to dodge the duplicate check.
    [DisallowMultipleComponent]
    public sealed class NetworkPlayerName : NetworkBehaviour
    {
        private static readonly List<NetworkPlayerName> SpawnedNames = new List<NetworkPlayerName>();

        private readonly NetworkVariable<FixedString32Bytes> _name = new NetworkVariable<FixedString32Bytes>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private string _text = string.Empty;
        private bool _submitted;

        public static IReadOnlyList<NetworkPlayerName> Spawned => SpawnedNames;

        // The name to show: the replicated one, or the default while it has not arrived.
        public string Display => PlayerNames.Display(_text, OwnerClientId);

        public override void OnNetworkSpawn()
        {
            SpawnedNames.Add(this);
            _name.OnValueChanged += OnChanged;
            _text = _name.Value.ToString();
            if (IsServer) Assign(string.Empty);
            if (IsOwner)
            {
                var requested = new FixedString32Bytes();
                requested.CopyFromTruncated(LocalPlayerName.Current);
                SubmitNameRpc(requested);
            }
        }

        public override void OnNetworkDespawn()
        {
            SpawnedNames.Remove(this);
            _name.OnValueChanged -= OnChanged;
        }

        public override void OnDestroy()
        {
            SpawnedNames.Remove(this);
            base.OnDestroy();
        }

        private void OnChanged(FixedString32Bytes previous, FixedString32Bytes current) => _text = current.ToString();

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SubmitNameRpc(FixedString32Bytes requested)
        {
            if (!IsServer || _submitted) return;
            _submitted = true;
            Assign(requested.ToString());
        }

        // Server: cleans `requested` against the names the other players hold and publishes the result.
        private void Assign(string requested)
        {
            var taken = new List<string>();
            foreach (var other in SpawnedNames)
                if (other != this && other.IsSpawned) taken.Add(other._name.Value.ToString());
            var final = PlayerNames.Resolve(requested, OwnerClientId, taken);
            _text = final;
            _name.Value = new FixedString32Bytes(final);
        }
    }
}

using System.Collections.Generic;
using HexFall.Player;
using Unity.Netcode;
using UnityEngine;

namespace HexFall.Net
{
    // The suit color of one networked wizard (DD-027: six wizards per match, no two alike).
    //  - The server picks a random color nobody else holds when the wizard spawns (WizardColorAssigner, over the
    //    colors of the wizards that are already spawned) and writes it once; everyone reads it.
    //  - Every machine applies it to the wizard's WizardSuit at spawn and whenever it changes (a NetworkVariable does
    //    not raise OnValueChanged for the value a client receives at spawn).
    //  - A color is free again as soon as its wizard despawns (it leaves the Spawned list).
    // If every color is taken (the server should have refused the player, see MatchApproval) the wizard keeps the
    // default color and the server logs a warning, rather than blocking the spawn.
    [DisallowMultipleComponent]
    public sealed class NetworkWizardColor : NetworkBehaviour
    {
        private static readonly List<NetworkWizardColor> SpawnedColors = new List<NetworkWizardColor>();

        // Source of the server's random pick; tests replace it to make the choice deterministic.
        public static System.Random Randomness { get; set; } = new System.Random();

        private readonly NetworkVariable<byte> _color = new NetworkVariable<byte>(
            (byte)WizardColor.Blue, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public static IReadOnlyList<NetworkWizardColor> Spawned => SpawnedColors;

        public WizardColor Color => (WizardColor)_color.Value;

        public override void OnNetworkSpawn()
        {
            SpawnedColors.Add(this);
            _color.OnValueChanged += OnChanged;
            if (IsServer) Assign();
            ApplyToSuit();
        }

        public override void OnNetworkDespawn()
        {
            SpawnedColors.Remove(this);
            _color.OnValueChanged -= OnChanged;
        }

        public override void OnDestroy()
        {
            SpawnedColors.Remove(this);
            base.OnDestroy();
        }

        private void OnChanged(byte previous, byte current) => ApplyToSuit();

        private void ApplyToSuit()
        {
            var suit = GetComponent<WizardSuit>();
            if (suit != null) suit.Color = Color;
        }

        // Server: takes a random color that no other spawned wizard wears.
        private void Assign()
        {
            var taken = new List<WizardColor>();
            foreach (var other in SpawnedColors)
                if (other != this && other.IsSpawned) taken.Add(other.Color);

            if (new WizardColorAssigner(Randomness).TryAssignLateJoiner(taken, out var color))
                _color.Value = (byte)color;
            else
                Debug.LogWarning("[Server] There is no free wizard color; the wizard keeps the default one.");
        }
    }
}

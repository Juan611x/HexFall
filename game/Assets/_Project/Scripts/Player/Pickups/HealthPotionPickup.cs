using HexFall.Player.Server;
using UnityEngine;

namespace HexFall.Player
{
    // Heals the wizard that touches it. Ignored while their health is full.
    public class HealthPotionPickup : Pickup
    {
        [SerializeField] private int healAmount = 100;

        public override PickupKind Kind => PickupKind.Heal;

        public override int Amount => healAmount;

        protected override bool TryApply(GameObject collector)
        {
            var vitals = collector.GetComponentInParent<PlayerVitals>();
            return vitals != null && vitals.Heal(healAmount);
        }
    }
}

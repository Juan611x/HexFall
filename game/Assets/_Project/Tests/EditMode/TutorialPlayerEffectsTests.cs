using System.Reflection;
using HexFall.Player;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    // What the tutorial does to the player: damage that bypasses the shield and never kills, and a drained shield.
    public class TutorialPlayerEffectsTests
    {
        [Test]
        public void NonLethalDamageLeavesAtLeastOneHealth()
        {
            var health = new Health(100);
            Assert.AreEqual(99, health.TakeNonLethal(500));
            Assert.AreEqual(1, health.Current);
            Assert.IsFalse(health.IsDead);
        }

        [Test]
        public void NonLethalDamageAppliesInFullWhenThereIsRoom()
        {
            var health = new Health(100);
            Assert.AreEqual(30, health.TakeNonLethal(30));
            Assert.AreEqual(70, health.Current);
        }

        [Test]
        public void NonLethalDamageAtOneHealthOrWithoutAmountDoesNothing()
        {
            var health = new Health(100);
            health.TakeNonLethal(500);
            Assert.AreEqual(0, health.TakeNonLethal(10));
            Assert.AreEqual(0, health.TakeNonLethal(0));
            Assert.AreEqual(0, health.TakeNonLethal(-5));
            Assert.AreEqual(1, health.Current);
        }

        [Test]
        public void NonLethalDamageStillStopsAtAHigherFloor()
        {
            var health = new Health(100, 20);
            Assert.AreEqual(80, health.TakeNonLethal(500));
            Assert.AreEqual(20, health.Current);
        }

        private static ShieldState Shield() => new ShieldState(3, 5f, 0.2f, 1f, 0.5f);

        [Test]
        public void DrainingTheShieldRemovesEveryCharge()
        {
            var shield = Shield();
            shield.Drain(0f);
            Assert.AreEqual(0, shield.Charges(0f));
            Assert.IsFalse(shield.HasCharge(0f));
        }

        [Test]
        public void ADrainedShieldRechargesOneChargeAtATimeFromTheDrain()
        {
            var shield = Shield();
            shield.Drain(10f);
            Assert.AreEqual(0, shield.Charges(14.9f));
            Assert.AreEqual(1, shield.Charges(15f));
        }

        [Test]
        public void ADrainedShieldCanBeRefilled()
        {
            var shield = Shield();
            shield.Drain(0f);
            Assert.IsTrue(shield.Refill(0f));
            Assert.AreEqual(3, shield.Charges(0f));
        }

        private static (GameObject, PlayerCombat, PlayerVitals) Wizard()
        {
            var go = new GameObject("Wizard");
            var combat = go.AddComponent<PlayerCombat>();
            Invoke(combat, "Awake");
            var vitals = go.AddComponent<PlayerVitals>();
            Invoke(vitals, "Awake");
            Invoke(vitals, "Start");
            return (go, combat, vitals);
        }

        [Test]
        public void TheCombatCanDrainItsShieldAndRefillIt()
        {
            var (go, combat, _) = Wizard();
            try
            {
                Assume.That(combat.ShieldCharges, Is.GreaterThan(0));
                combat.DrainShield();
                Assert.AreEqual(0, combat.ShieldCharges);
                Assert.IsTrue(combat.RefillShield());
                Assert.AreEqual(combat.MaxShieldCharges, combat.ShieldCharges);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void UnblockableDamageSkipsTheShieldAndNeverKills()
        {
            var (go, combat, vitals) = Wizard();
            try
            {
                var charges = combat.ShieldCharges;
                vitals.TakeUnblockableDamage(40);
                Assert.AreEqual(60, vitals.Status.Health);
                Assert.AreEqual(charges, combat.ShieldCharges);
                vitals.TakeUnblockableDamage(1000);
                Assert.AreEqual(1, vitals.Status.Health);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AReplicatedViewIgnoresUnblockableDamage()
        {
            var (go, _, vitals) = Wizard();
            try
            {
                vitals.UseReplicatedState(true);
                vitals.ApplyReplicated(100, 100, 3, 3);
                vitals.TakeUnblockableDamage(40);
                Assert.AreEqual(100, vitals.Status.Health);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // Unblockable damage is staged as a projectile hit so the player notices it: the local damage signal
        // (indicator, vignette, camera shake) and the body feedback (damage number, shell, recoil).
        private static System.Collections.Generic.List<LocalDamage> RecordLocalDamage(out System.Action stop)
        {
            var seen = new System.Collections.Generic.List<LocalDamage>();
            System.Action<LocalDamage> record = seen.Add;
            LocalDamageFeed.Received += record;
            stop = () => LocalDamageFeed.Received -= record;
            return seen;
        }

        [Test]
        public void UnblockableDamageIsReportedAsAHitFromAwayFromTheWizard()
        {
            var (go, _, vitals) = Wizard();
            var seen = RecordLocalDamage(out var stop);
            try
            {
                vitals.TakeUnblockableDamage(40);
                Assert.AreEqual(1, seen.Count);
                Assert.AreEqual(40, seen[0].Taken);
                Assert.AreEqual(ParryGrade.None, seen[0].Grade, "a staged hit is never a shield block");
                Assert.AreEqual(100, seen[0].MaxHealth);
                Assert.Greater(Vector3.Distance(seen[0].Origin, go.transform.position), 3f, "the shot comes from a distance");
            }
            finally
            {
                stop();
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void UnblockableDamageShowsItsNumberAtTheWizardsChest()
        {
            var (go, _, vitals) = Wizard();
            go.transform.position = new Vector3(5f, 2f, -3f);
            var dealt = new System.Collections.Generic.List<(Vector3, int)>();
            System.Action<Vector3, int> record = (at, amount) => dealt.Add((at, amount));
            DamageFeed.Dealt += record;
            go.AddComponent<HitFeedback>();
            try
            {
                vitals.TakeUnblockableDamage(40);
                Assert.AreEqual(1, dealt.Count);
                var (at, amount) = dealt[0];
                Assert.AreEqual(40, amount);
                Assert.AreEqual(3.3f, at.y, 0.2f, "chest height above the wizard's feet");
                var flat = at - go.transform.position;
                flat.y = 0f;
                Assert.Less(flat.magnitude, 0.5f, "on the body");
            }
            finally
            {
                DamageFeed.Dealt -= record;
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TheStagedHitReportsOnlyTheDamageThatLanded()
        {
            var (go, _, vitals) = Wizard();
            var seen = RecordLocalDamage(out var stop);
            try
            {
                vitals.TakeUnblockableDamage(1000);
                vitals.TakeUnblockableDamage(10);
                Assert.AreEqual(1, seen.Count, "at the last health point nothing lands, so nothing is shown");
                Assert.AreEqual(99, seen[0].Taken);
            }
            finally
            {
                stop();
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AReplicatedViewStagesNoHit()
        {
            var (go, _, vitals) = Wizard();
            var seen = RecordLocalDamage(out var stop);
            try
            {
                vitals.UseReplicatedState(true);
                vitals.TakeUnblockableDamage(40);
                Assert.AreEqual(0, seen.Count);
            }
            finally
            {
                stop();
                Object.DestroyImmediate(go);
            }
        }

        private static void Invoke(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, null);
    }
}

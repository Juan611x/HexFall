using HexFall.Net;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // Which part of the cast pipeline runs on one instance of a player: the owner relays its casts, the server
    // simulates every player's casts without reading input, and every client but the caster draws replicas.
    public class CombatRolesTests
    {
        [Test]
        public void Offline_nothing_is_networked()
        {
            var roles = CombatRoles.Resolve(false, false, false, true);
            Assert.IsFalse(roles.Relays);
            Assert.IsFalse(roles.Simulates);
            Assert.IsFalse(roles.DrawsReplicas);
            Assert.IsFalse(roles.PredictsOwnCast);
        }

        [Test]
        public void A_client_owner_relays_and_predicts_but_does_not_simulate_or_draw_replicas_of_itself()
        {
            var roles = CombatRoles.Resolve(true, false, true, true);
            Assert.IsTrue(roles.Relays);
            Assert.IsTrue(roles.PredictsOwnCast);
            Assert.IsFalse(roles.Simulates);
            Assert.IsFalse(roles.DrawsReplicas);
        }

        [Test]
        public void A_remote_copy_on_a_client_draws_replicas_only()
        {
            var roles = CombatRoles.Resolve(true, false, true, false);
            Assert.IsTrue(roles.DrawsReplicas);
            Assert.IsFalse(roles.Relays);
            Assert.IsFalse(roles.Simulates);
            Assert.IsFalse(roles.PredictsOwnCast);
        }

        [Test]
        public void On_a_dedicated_server_every_copy_simulates_and_nothing_is_drawn()
        {
            foreach (var owner in new[] { true, false })
            {
                var roles = CombatRoles.Resolve(true, true, false, owner);
                Assert.IsTrue(roles.Simulates, "the server simulates every player's casts");
                Assert.IsFalse(roles.DrawsReplicas, "there is no screen to draw on");
                Assert.IsFalse(roles.PredictsOwnCast);
            }
        }

        [Test]
        public void The_host_owner_relays_to_itself_simulates_and_predicts_but_draws_no_replica_of_itself()
        {
            var roles = CombatRoles.Resolve(true, true, true, true);
            Assert.IsTrue(roles.Relays);
            Assert.IsTrue(roles.Simulates);
            Assert.IsTrue(roles.PredictsOwnCast);
            Assert.IsFalse(roles.DrawsReplicas);
        }

        [Test]
        public void The_host_draws_replicas_of_the_other_players()
        {
            var roles = CombatRoles.Resolve(true, true, true, false);
            Assert.IsTrue(roles.Simulates);
            Assert.IsTrue(roles.DrawsReplicas);
            Assert.IsFalse(roles.Relays);
        }

        [Test]
        public void Simulation_never_needs_input_or_a_camera()
        {
            Assert.IsFalse(CombatRoles.Resolve(true, true, false, false).NeedsLocalCamera);
            Assert.IsTrue(CombatRoles.Resolve(true, false, true, true).NeedsLocalCamera, "only the owner aims with its camera");
            Assert.IsFalse(CombatRoles.Resolve(true, false, true, false).NeedsLocalCamera);
        }

        [Test]
        public void The_player_control_rules_keep_combat_input_owner_only()
        {
            Assert.IsTrue(PlayerControlRules.Resolve(true, true).RunsOwnerSystems);
            Assert.IsFalse(PlayerControlRules.Resolve(true, false).RunsOwnerSystems, "a remote copy never runs PlayerCombat");
        }
    }
}

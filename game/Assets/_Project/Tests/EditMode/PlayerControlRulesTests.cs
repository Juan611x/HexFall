using HexFall.Net;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    // Which player-side systems run on an instance: everything offline, only the owner once spawned.
    public class PlayerControlRulesTests
    {
        [Test]
        public void Offline_the_player_keeps_full_local_control()
        {
            var control = PlayerControlRules.Resolve(isSpawned: false, isOwner: false);

            Assert.IsTrue(control.ReadsInput);
            Assert.IsTrue(control.SimulatesMotor);
            Assert.IsTrue(control.DrivesCamera);
        }

        [Test]
        public void Spawned_owner_reads_input_simulates_and_drives_the_camera()
        {
            var control = PlayerControlRules.Resolve(isSpawned: true, isOwner: true);

            Assert.IsTrue(control.ReadsInput);
            Assert.IsTrue(control.SimulatesMotor);
            Assert.IsTrue(control.DrivesCamera);
        }

        [Test]
        public void Spawned_non_owner_is_a_passive_copy()
        {
            var control = PlayerControlRules.Resolve(isSpawned: true, isOwner: false);

            Assert.IsFalse(control.ReadsInput);
            Assert.IsFalse(control.SimulatesMotor);
            Assert.IsFalse(control.DrivesCamera);
        }

        [Test]
        public void Losing_control_releases_the_cursor_the_instance_held()
        {
            var passive = PlayerControlRules.Resolve(isSpawned: true, isOwner: false);

            Assert.IsTrue(PlayerControlRules.ReleasesCursor(hadControl: true, next: passive));
        }

        [Test]
        public void A_copy_that_never_had_control_does_not_touch_the_cursor()
        {
            var passive = PlayerControlRules.Resolve(isSpawned: true, isOwner: false);

            Assert.IsFalse(PlayerControlRules.ReleasesCursor(hadControl: false, next: passive));
        }

        [Test]
        public void Keeping_or_gaining_control_never_releases_the_cursor()
        {
            var owner = PlayerControlRules.Resolve(isSpawned: true, isOwner: true);

            Assert.IsFalse(PlayerControlRules.ReleasesCursor(hadControl: true, next: owner));
            Assert.IsFalse(PlayerControlRules.ReleasesCursor(hadControl: false, next: owner));
        }

        [Test]
        public void Owner_and_offline_players_run_the_owner_only_systems()
        {
            foreach (var spawned in new[] { false, true })
            {
                var control = PlayerControlRules.Resolve(isSpawned: spawned, isOwner: true);

                Assert.IsTrue(control.RunsOwnerSystems);
                Assert.IsFalse(control.MirrorsNetworkState);
            }
            Assert.IsTrue(PlayerControlRules.Resolve(isSpawned: false, isOwner: false).RunsOwnerSystems);
        }

        [Test]
        public void A_remote_copy_skips_the_owner_only_systems_and_mirrors_the_network_state()
        {
            var control = PlayerControlRules.Resolve(isSpawned: true, isOwner: false);

            Assert.IsFalse(control.RunsOwnerSystems);
            Assert.IsTrue(control.MirrorsNetworkState);
        }

        [Test]
        public void A_dead_owner_stops_reading_input_and_moving_but_keeps_its_camera_and_hud()
        {
            var dead = PlayerControlRules.Resolve(isSpawned: true, isOwner: true, alive: false);

            Assert.IsFalse(dead.ReadsInput);
            Assert.IsFalse(dead.SimulatesMotor);
            Assert.IsTrue(dead.DrivesCamera, "the owner still watches the match");
            Assert.IsTrue(dead.RunsOwnerSystems, "the HUD keeps showing its vitals");
            Assert.IsFalse(dead.MirrorsNetworkState, "its own publish is not mirrored back");

            var alive = PlayerControlRules.Resolve(isSpawned: true, isOwner: true, alive: true);
            Assert.IsTrue(alive.ReadsInput, "a respawn gives control back");
        }

        [Test]
        public void Being_dead_changes_nothing_for_remote_copies_or_an_offline_player()
        {
            var remote = PlayerControlRules.Resolve(isSpawned: true, isOwner: false, alive: false);
            Assert.IsFalse(remote.ReadsInput);
            Assert.IsFalse(remote.RunsOwnerSystems);
            Assert.IsTrue(remote.MirrorsNetworkState);

            var offline = PlayerControlRules.Resolve(isSpawned: false, isOwner: true, alive: false);
            Assert.IsTrue(offline.ReadsInput, "offline there is no server to say the player died");
        }

        [Test]
        public void A_rising_owner_reads_no_input_and_stays_put_but_keeps_camera_and_hud()
        {
            var rising = PlayerControlRules.Resolve(isSpawned: true, isOwner: true, alive: true, rising: true);

            Assert.IsFalse(rising.ReadsInput);
            Assert.IsFalse(rising.SimulatesMotor, "it must not drift or be pushed while it rises");
            Assert.IsTrue(rising.DrivesCamera);
            Assert.IsTrue(rising.RunsOwnerSystems);
            Assert.IsFalse(rising.MirrorsNetworkState);

            var done = PlayerControlRules.Resolve(isSpawned: true, isOwner: true, alive: true, rising: false);
            Assert.IsTrue(done.ReadsInput, "control returns when the window ends");
            Assert.IsTrue(done.SimulatesMotor);
        }

        [Test]
        public void A_dead_or_rising_owner_still_looks_around_and_keeps_the_cursor_locked()
        {
            var dead = PlayerControlRules.Resolve(isSpawned: true, isOwner: true, alive: false);
            var rising = PlayerControlRules.Resolve(isSpawned: true, isOwner: true, alive: true, rising: true);

            foreach (var control in new[] { dead, rising })
            {
                Assert.IsTrue(control.Looks, "the camera orbits the body");
                Assert.IsFalse(control.ReadsInput, "but nothing else is read");
                Assert.IsFalse(PlayerControlRules.ReleasesCursor(hadControl: true, next: control));
            }
        }

        [Test]
        public void Full_control_looks_and_a_passive_copy_does_not()
        {
            Assert.IsTrue(PlayerControlRules.Resolve(isSpawned: true, isOwner: true).Looks);
            Assert.IsTrue(PlayerControlRules.Resolve(isSpawned: false, isOwner: false).Looks);
            Assert.IsFalse(PlayerControlRules.Resolve(isSpawned: true, isOwner: false).Looks);
            Assert.IsFalse(PlayerControlRules.Resolve(isSpawned: true, isOwner: false, alive: false).Looks);
        }

        [Test]
        public void Dying_or_rising_keeps_the_cursor_and_losing_the_owner_releases_it()
        {
            var dead = PlayerControlRules.Resolve(isSpawned: true, isOwner: true, alive: false);
            var rising = PlayerControlRules.Resolve(isSpawned: true, isOwner: true, alive: true, rising: true);
            var passive = PlayerControlRules.Resolve(isSpawned: true, isOwner: false, alive: false);

            Assert.IsFalse(PlayerControlRules.ReleasesCursor(hadControl: true, next: rising), "dead to rising");
            Assert.IsFalse(PlayerControlRules.ReleasesCursor(hadControl: true, next: dead));
            Assert.IsTrue(PlayerControlRules.ReleasesCursor(hadControl: true, next: passive), "ownership lost while dead");
        }

        [Test]
        public void Only_the_look_action_passes_while_the_owner_only_looks()
        {
            var dead = PlayerControlRules.Resolve(isSpawned: true, isOwner: true, alive: false);
            var alive = PlayerControlRules.Resolve(isSpawned: true, isOwner: true);

            Assert.IsTrue(PlayerControlRules.AllowsAction(dead, "Look"));
            foreach (var name in new[] { "Move", "Jump", "Sprint", "Attack", "Parry", "Crouch", "Interact", "Scoreboard" })
            {
                Assert.IsFalse(PlayerControlRules.AllowsAction(dead, name), name);
                Assert.IsTrue(PlayerControlRules.AllowsAction(alive, name), name);
            }
        }

        [Test]
        public void Rising_changes_nothing_for_remote_copies_or_an_offline_player()
        {
            var remote = PlayerControlRules.Resolve(isSpawned: true, isOwner: false, alive: true, rising: true);
            Assert.IsFalse(remote.ReadsInput);
            Assert.IsFalse(remote.RunsOwnerSystems);
            Assert.IsTrue(remote.MirrorsNetworkState);

            var offline = PlayerControlRules.Resolve(isSpawned: false, isOwner: true, alive: true, rising: true);
            Assert.IsTrue(offline.ReadsInput, "offline there is no server to start a rise");
        }

        [Test]
        public void Only_the_owner_of_a_spawned_player_that_can_commit_syncs_a_teleport()
        {
            Assert.IsTrue(PlayerControlRules.SyncsTeleport(isSpawned: true, isOwner: true, canCommit: true));
            Assert.IsFalse(PlayerControlRules.SyncsTeleport(isSpawned: false, isOwner: true, canCommit: true), "offline");
            Assert.IsFalse(PlayerControlRules.SyncsTeleport(isSpawned: true, isOwner: false, canCommit: true), "remote copy");
            Assert.IsFalse(PlayerControlRules.SyncsTeleport(isSpawned: true, isOwner: true, canCommit: false), "no authority");
        }

        [Test]
        public void An_instance_keeps_the_cursor_unless_a_network_is_about_to_decide_for_it()
        {
            Assert.IsTrue(PlayerControlRules.ControlsCursorBeforeSpawn(networkActive: false), "never spawns: offline full control");
            Assert.IsFalse(PlayerControlRules.ControlsCursorBeforeSpawn(networkActive: true), "spawn decides who owns the cursor");
        }
    }
}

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
    }
}

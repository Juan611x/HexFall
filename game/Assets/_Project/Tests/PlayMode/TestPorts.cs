using UnityEngine;

namespace HexFall.Net.Tests
{
    // The loopback port a host test listens on. The editor and a Multiplayer Play Mode virtual player ("Player 2")
    // both run the PlayMode tests at the same time, so each process shifts its ports: the main editor keeps the
    // numbers written in the tests and a virtual project clone adds 1000, so the two never fight for one port.
    public static class TestPorts
    {
        private const int CloneShift = 1000;

        public static ushort For(int port) => (ushort)(port + (IsVirtualProjectClone ? CloneShift : 0));

        private static bool IsVirtualProjectClone => Application.dataPath.Replace("\\", "/").Contains("/Library/VP/");
    }
}

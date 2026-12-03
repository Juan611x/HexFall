using System;

namespace HexFall.Net
{
    // The combat time base on the server. The combat domain (ServerCombatant, SpellCaster, ShieldState) keeps
    // time as a float, while NetworkManager.ServerTime.Time is a double that keeps growing for as long as the
    // process runs: a float cast of it loses its millisecond resolution after a few hours and its frame
    // resolution after about 12 days. So the domain is given seconds since the first reading of the session
    // (a float is exact to well under a millisecond for the first hour), and every combatant of a server
    // shares one origin so their times can be compared. (MovementValidator already takes the double directly.)
    public sealed class CombatClock
    {
        private static CombatClock _shared;

        private double _origin;
        private bool _started;

        // Players holding the shared clock (spawned players on the server).
        public static int Users { get; private set; }

        // The clock every combatant of this server session shares; created by the first acquirer and dropped
        // when the last one releases it, so the next session starts again at zero.
        public static CombatClock Acquire()
        {
            if (Users == 0) _shared = new CombatClock();
            Users++;
            return _shared;
        }

        public static void Release()
        {
            if (Users == 0) return;
            Users--;
            if (Users == 0) _shared = null;
        }

        // Seconds since the first reading (0 for that reading, never negative).
        public float Now(double serverTime)
        {
            if (!_started)
            {
                _started = true;
                _origin = serverTime;
            }
            return (float)Math.Max(0.0, serverTime - _origin);
        }

        public void Reset() => _started = false;
    }
}

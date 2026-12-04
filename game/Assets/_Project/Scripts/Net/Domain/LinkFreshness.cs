namespace HexFall.Net
{
    // Judges whether the owner's link is healthy from how recently an update (a state change or a liveness
    // beat) arrived. The beat is low-rate, so most network ticks see no new update even on a healthy link;
    // the link counts as fresh until staleAfterSeconds pass without one, and only the time beyond that is a
    // stall (MovementValidator.Hold credits it).
    public sealed class LinkFreshness
    {
        private readonly double _staleAfter;
        private int _seenUpdates;
        private double _lastUpdateTime;
        private bool _started;

        public LinkFreshness(double staleAfterSeconds)
        {
            _staleAfter = staleAfterSeconds;
        }

        // updates: the running count of updates received; now: server time of this tick.
        public bool Observe(int updates, double now)
        {
            if (!_started || updates != _seenUpdates)
            {
                _started = true;
                _seenUpdates = updates;
                _lastUpdateTime = now;
            }
            return now - _lastUpdateTime <= _staleAfter;
        }
    }
}

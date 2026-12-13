using System;

namespace HexFall.Player
{
    // Where a training dummy announces every hit it actually takes, after the hit is applied (a hit on an
    // already-dead dummy is ignored and not reported). Hits from any source arrive here, including a dummy
    // shooter's bolts, so listeners decide whose hits count.
    public static class DummyHitFeed
    {
        public static event Action<HitInfo> Hit;

        public static void Report(HitInfo hit) => Hit?.Invoke(hit);
    }
}

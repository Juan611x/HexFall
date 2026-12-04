using UnityEngine;

namespace HexFall.Net
{
    // What a ground query under a sampled position found: whether there is ground and its height.
    public readonly struct GroundProbeResult
    {
        public GroundProbeResult(bool hit, float groundY)
        {
            Hit = hit;
            GroundY = groundY;
        }

        public static GroundProbeResult None => default;

        public bool Hit { get; }
        public float GroundY { get; }
    }

    // The server's eyes on the level: the validator asks it whether a position has ground under it. The pure
    // validator never touches physics; PhysicsGroundProbe is the adapter that does.
    public interface IGroundProbe
    {
        GroundProbeResult Probe(Vector3 position);
    }
}

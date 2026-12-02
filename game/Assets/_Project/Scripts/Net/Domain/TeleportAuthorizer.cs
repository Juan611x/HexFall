using System.Collections.Generic;
using HexFall.World.RuneCircles;
using UnityEngine;

namespace HexFall.Net
{
    // One rune-circle teleport as the server registers it: stand on the source footprint, arrive at the
    // destination (a feet position). Built from the scene by RuneCircleLinkDiscovery.
    public readonly struct TeleportLink
    {
        public TeleportLink(Vector3 sourceCentre, Quaternion sourceRotation, float sourceRadius, float sourceMinHeight,
            float sourceMaxHeight, Vector3 destination, float cooldownSeconds)
        {
            SourceCentre = sourceCentre;
            SourceRotation = sourceRotation;
            SourceRadius = sourceRadius;
            SourceMinHeight = sourceMinHeight;
            SourceMaxHeight = sourceMaxHeight;
            Destination = destination;
            CooldownSeconds = cooldownSeconds;
        }

        public Vector3 SourceCentre { get; }
        public Quaternion SourceRotation { get; }
        public float SourceRadius { get; }
        // Feet height band relative to the source circle's up axis (the circle's own trigger footprint).
        public float SourceMinHeight { get; }
        public float SourceMaxHeight { get; }
        public Vector3 Destination { get; }
        // The circle's own gate cooldown, between two firings.
        public float CooldownSeconds { get; }
    }

    // Decides whether a declared teleport is one the level offers (DD-024): the player's last accepted feet
    // position must be on (or within teleportSourceTolerance of) the footprint of a source circle and the
    // declared destination within teleportDestinationTolerance of that circle's arrival point. A circle can be
    // used again by the same player only after teleportCircleCooldownFactor of its own gate cooldown (the
    // gate runs on the owner; this is the server's copy of it, with a margin for jitter). Pure; one instance
    // per player because the cooldowns are per player.
    public sealed class TeleportAuthorizer
    {
        private readonly IReadOnlyList<TeleportLink> _links;
        private readonly MovementTuning _tuning;
        private readonly double[] _lastUse;
        private readonly bool[] _used;

        public TeleportAuthorizer(IReadOnlyList<TeleportLink> links, MovementTuning tuning)
        {
            _links = links;
            _tuning = tuning;
            _lastUse = new double[links.Count];
            _used = new bool[links.Count];
        }

        public int LinkCount => _links.Count;

        // from: the last accepted feet position; destination: the declared feet position. Authorizing starts
        // the circle's cooldown; a refusal changes nothing.
        public bool TryAuthorize(Vector3 from, Vector3 destination, double time)
        {
            var tolerance = _tuning.teleportSourceTolerance;
            for (var i = 0; i < _links.Count; i++)
            {
                var link = _links[i];
                if (!RuneCircleFootprint.Contains(link.SourceCentre, link.SourceRotation, from, link.SourceRadius + tolerance,
                        link.SourceMinHeight - tolerance, link.SourceMaxHeight + tolerance)) continue;
                if (Vector3.Distance(destination, link.Destination) > _tuning.teleportDestinationTolerance) continue;
                if (_used[i] && time - _lastUse[i] < link.CooldownSeconds * _tuning.teleportCircleCooldownFactor) continue;

                _used[i] = true;
                _lastUse[i] = time;
                return true;
            }
            return false;
        }
    }
}

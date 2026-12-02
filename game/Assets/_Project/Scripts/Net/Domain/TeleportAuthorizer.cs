using System.Collections.Generic;
using HexFall.World.RuneCircles;
using UnityEngine;

namespace HexFall.Net
{
    // One rune-circle teleport as the server registers it: stand on the source footprint, arrive at the
    // destination (a feet position). Built from the scene by RuneCircleLinkDiscovery.
    public readonly struct TeleportLink
    {
        // id: a stable identity of the source circle (so its cooldown and lock follow it when the registry is
        // rebuilt). 0 means "none": the link is then identified by its place in the list.
        public TeleportLink(Vector3 sourceCentre, Quaternion sourceRotation, float sourceRadius, float sourceMinHeight,
            float sourceMaxHeight, Vector3 destination, float cooldownSeconds, int id = 0)
        {
            SourceCentre = sourceCentre;
            SourceRotation = sourceRotation;
            SourceRadius = sourceRadius;
            SourceMinHeight = sourceMinHeight;
            SourceMaxHeight = sourceMaxHeight;
            Destination = destination;
            CooldownSeconds = cooldownSeconds;
            Id = id;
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
        public int Id { get; }
    }

    // Where the authorizer reads the level's links from. Links is read at every authorization, so positions are
    // current; Rescan is the authorizer's request for a fresh look at the level when a declaration matched
    // nothing (a circle enabled or loaded since the last look). It returns false when it declined to scan
    // (rate limit), in which case there is nothing new to retry against.
    public interface ITeleportLinkSource
    {
        IReadOnlyList<TeleportLink> Links { get; }
        bool Rescan(double time);
    }

    // A fixed list of links, for tests and for callers that register links by hand.
    public sealed class StaticTeleportLinkSource : ITeleportLinkSource
    {
        public StaticTeleportLinkSource(IReadOnlyList<TeleportLink> links) => Links = links;

        public IReadOnlyList<TeleportLink> Links { get; }

        public bool Rescan(double time) => false;
    }

    // Decides whether a declared teleport is one the level offers (DD-024): the player's last accepted feet
    // position must be on (or within teleportSourceTolerance of) the footprint of a source circle and the
    // declared destination within teleportDestinationTolerance of that circle's arrival point. A circle can be
    // used again by the same player only after teleportCircleCooldownFactor of its own gate cooldown (the
    // gate runs on the owner; this is the server's copy of it, with a margin for jitter).
    // The owner's gate also locks the circle a player arrives at until the player has left its footprint, so a
    // pair of linked circles cannot be bounced between. The server mirrors that: authorizing a teleport locks
    // every link whose source footprint contains the arrival point, and Observe, fed with each accepted feet
    // position, unlocks a link once the player is outside its footprint (the exact footprint, no tolerance).
    // Pure; one instance per player because the cooldowns and locks are per player.
    public sealed class TeleportAuthorizer
    {
        private readonly ITeleportLinkSource _source;
        private readonly MovementTuning _tuning;
        private readonly Dictionary<int, double> _lastUse = new Dictionary<int, double>();
        private readonly HashSet<int> _locked = new HashSet<int>();

        public TeleportAuthorizer(IReadOnlyList<TeleportLink> links, MovementTuning tuning)
            : this(new StaticTeleportLinkSource(links), tuning)
        {
        }

        public TeleportAuthorizer(ITeleportLinkSource source, MovementTuning tuning)
        {
            _source = source;
            _tuning = tuning;
        }

        public int LinkCount => _source.Links.Count;

        private static int Key(in TeleportLink link, int index) => link.Id != 0 ? link.Id : -(index + 1);

        // from: the last accepted feet position; destination: the declared feet position. Authorizing starts
        // the circle's cooldown and locks the links at the arrival; a refusal changes nothing. When nothing
        // matches, the source gets one chance to rescan the level and the declaration is tried again.
        public bool TryAuthorize(Vector3 from, Vector3 destination, double time)
        {
            if (TryMatch(_source.Links, from, destination, time)) return true;
            return _source.Rescan(time) && TryMatch(_source.Links, from, destination, time);
        }

        // An accepted feet position of the player: a link locked by an arrival opens again once the player
        // stands outside its source footprint.
        public void Observe(Vector3 feet)
        {
            if (_locked.Count == 0) return;
            var links = _source.Links;
            for (var i = 0; i < links.Count; i++)
            {
                var key = Key(links[i], i);
                if (_locked.Contains(key) && !InFootprint(links[i], feet, 0f)) _locked.Remove(key);
            }
        }

        private bool TryMatch(IReadOnlyList<TeleportLink> links, Vector3 from, Vector3 destination, double time)
        {
            var tolerance = _tuning.teleportSourceTolerance;
            for (var i = 0; i < links.Count; i++)
            {
                var link = links[i];
                var key = Key(link, i);
                if (_locked.Contains(key)) continue;
                if (!InFootprint(link, from, tolerance)) continue;
                if (Vector3.Distance(destination, link.Destination) > _tuning.teleportDestinationTolerance) continue;
                if (_lastUse.TryGetValue(key, out var last) && time - last < link.CooldownSeconds * _tuning.teleportCircleCooldownFactor) continue;

                _lastUse[key] = time;
                LockLinksAt(links, link.Destination);
                return true;
            }
            return false;
        }

        private void LockLinksAt(IReadOnlyList<TeleportLink> links, Vector3 arrival)
        {
            for (var i = 0; i < links.Count; i++)
                if (InFootprint(links[i], arrival, 0f)) _locked.Add(Key(links[i], i));
        }

        private static bool InFootprint(in TeleportLink link, Vector3 feet, float tolerance) =>
            RuneCircleFootprint.Contains(link.SourceCentre, link.SourceRotation, feet, link.SourceRadius + tolerance,
                link.SourceMinHeight - tolerance, link.SourceMaxHeight + tolerance);
    }
}

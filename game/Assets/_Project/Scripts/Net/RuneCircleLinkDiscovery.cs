using System.Collections.Generic;
using HexFall.World.RuneCircles;
using UnityEngine;

namespace HexFall.Net
{
    // Reads the teleports the level offers from the rune circles in the scene: every TeleportEffect with a
    // destination is one link, from its own circle's footprint to the destination circle's arrival point. No
    // positions are hardcoded: moving or adding a circle in the scene moves or adds the link.
    public static class RuneCircleLinkDiscovery
    {
        // Every active teleport effect in the loaded scenes.
        public static TeleportEffect[] FindEffects() => Object.FindObjectsByType<TeleportEffect>();

        public static List<TeleportLink> Discover() => Build(FindEffects());

        // The links of the given effects, read from where their circles are now. Effects that are destroyed,
        // inactive or without a destination or circle make no link.
        public static List<TeleportLink> Build(IEnumerable<TeleportEffect> effects) => BuildInto(effects, new List<TeleportLink>());

        // Same, into a list the caller reuses (the server reads the links on every sample).
        public static List<TeleportLink> BuildInto(IEnumerable<TeleportEffect> effects, List<TeleportLink> links)
        {
            links.Clear();
            foreach (var effect in effects)
            {
                if (effect == null || !effect.isActiveAndEnabled) continue;
                var destination = effect.Destination;
                var source = effect.GetComponent<RuneCircle>();
                if (destination == null || source == null) continue;

                var arrival = destination.transform.position + Vector3.up * effect.ArrivalLift;
                links.Add(new TeleportLink(source.transform.position, source.transform.rotation, source.Radius,
                    source.MinHeight, source.MaxHeight, arrival, source.Gate.cooldownSeconds, effect.GetEntityId().GetHashCode()));
            }
            return links;
        }
    }

    // The level's links, kept live. The effects are remembered and their links rebuilt at every read, so a circle
    // that moved or was disabled is judged where it is now. Circles that appeared since the last scan (enabled
    // later, loaded additively) are found by Rescan, which the authorizer calls when a declaration matches
    // nothing, at most once per refreshSeconds so a client declaring nonsense cannot make the server scan the
    // scene every tick.
    public sealed class SceneTeleportLinkSource : ITeleportLinkSource
    {
        private readonly float _refreshSeconds;
        private List<TeleportEffect> _effects = new List<TeleportEffect>();
        private readonly List<TeleportLink> _links = new List<TeleportLink>();
        private double _lastScan = double.NegativeInfinity;

        public SceneTeleportLinkSource(float refreshSeconds) => _refreshSeconds = refreshSeconds;

        public IReadOnlyList<TeleportLink> Links => RuneCircleLinkDiscovery.BuildInto(_effects, _links);

        public bool Rescan(double time)
        {
            if (time - _lastScan < _refreshSeconds) return false;
            _lastScan = time;
            _effects = new List<TeleportEffect>(RuneCircleLinkDiscovery.FindEffects());
            return true;
        }
    }
}

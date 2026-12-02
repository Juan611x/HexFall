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
        public static List<TeleportLink> Discover()
        {
            var links = new List<TeleportLink>();
            foreach (var effect in Object.FindObjectsByType<TeleportEffect>())
            {
                var destination = effect.Destination;
                var source = effect.GetComponent<RuneCircle>();
                if (destination == null || source == null) continue;

                var arrival = destination.transform.position + Vector3.up * effect.ArrivalLift;
                links.Add(new TeleportLink(source.transform.position, source.transform.rotation, source.Radius,
                    source.MinHeight, source.MaxHeight, arrival, source.Gate.cooldownSeconds));
            }
            return links;
        }
    }
}

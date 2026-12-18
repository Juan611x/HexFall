using UnityEngine;

namespace HexFall.Surfaces
{
    // Finds the surface under a collider hit; the point lets terrain resolvers sample painted layers.
    public interface ISurfaceResolver
    {
        SurfaceDefinition Resolve(Collider collider, int triangleIndex);
        SurfaceDefinition Resolve(Collider collider, int triangleIndex, Vector3 point);
    }

    public static class SurfaceResolverExtensions
    {
        // Adapter for physics queries that return a RaycastHit.
        public static SurfaceDefinition Resolve(this ISurfaceResolver resolver, RaycastHit hit)
        {
            return resolver.Resolve(hit.collider, hit.triangleIndex, hit.point);
        }
    }
}

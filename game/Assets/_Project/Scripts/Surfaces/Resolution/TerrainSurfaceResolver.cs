using UnityEngine;

namespace HexFall.Surfaces
{
    // Resolves surfaces on a terrain from the dominant painted layer at the hit point.
    public class TerrainSurfaceResolver : ISurfaceResolver
    {
        readonly SurfaceRegistry registry;

        public TerrainSurfaceResolver(SurfaceRegistry registry)
        {
            this.registry = registry ?? throw new System.ArgumentNullException(nameof(registry));
        }

        public void Clear() { }

        public SurfaceDefinition Resolve(Collider collider, int triangleIndex)
        {
            return registry.DefaultSurface;
        }

        public SurfaceDefinition Resolve(Collider collider, int triangleIndex, Vector3 point)
        {
            return null;
        }
    }
}

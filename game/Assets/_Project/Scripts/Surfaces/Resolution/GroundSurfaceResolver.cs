using UnityEngine;

namespace HexFall.Surfaces
{
    // Routes terrain colliders to the terrain resolver and everything else to the mesh resolver.
    public class GroundSurfaceResolver : ISurfaceResolver
    {
        readonly MeshSurfaceResolver mesh;
        readonly TerrainSurfaceResolver terrain;

        public GroundSurfaceResolver(SurfaceRegistry registry)
        {
            mesh = new MeshSurfaceResolver(registry);
            terrain = new TerrainSurfaceResolver(registry);
        }

        public void Clear()
        {
            mesh.Clear();
            terrain.Clear();
        }

        public SurfaceDefinition Resolve(Collider collider, int triangleIndex)
        {
            return mesh.Resolve(collider, triangleIndex);
        }

        public SurfaceDefinition Resolve(Collider collider, int triangleIndex, Vector3 point)
        {
            return collider is TerrainCollider
                ? terrain.Resolve(collider, triangleIndex, point)
                : mesh.Resolve(collider, triangleIndex);
        }
    }
}

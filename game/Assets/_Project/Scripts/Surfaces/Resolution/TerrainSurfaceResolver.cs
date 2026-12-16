using System.Collections.Generic;
using UnityEngine;

namespace HexFall.Surfaces
{
    // Resolves surfaces on a terrain from the dominant painted layer at the hit point.
    public class TerrainSurfaceResolver : ISurfaceResolver
    {
        readonly SurfaceRegistry registry;
        readonly Dictionary<TerrainData, Texture[]> texturesByData = new Dictionary<TerrainData, Texture[]>();

        public TerrainSurfaceResolver(SurfaceRegistry registry)
        {
            this.registry = registry ?? throw new System.ArgumentNullException(nameof(registry));
        }

        // Call after swapping terrain layers at runtime.
        public void Clear() => texturesByData.Clear();

        // Without a hit point the layer cannot be sampled.
        public SurfaceDefinition Resolve(Collider collider, int triangleIndex)
        {
            return registry.DefaultSurface;
        }

        public SurfaceDefinition Resolve(Collider collider, int triangleIndex, Vector3 point)
        {
            if (!(collider is TerrainCollider terrainCollider)) return registry.DefaultSurface;

            var terrain = terrainCollider.GetComponent<Terrain>();
            var data = terrainCollider.terrainData;
            if (terrain == null || data == null) return registry.DefaultSurface;

            var textures = GetTextures(data);
            if (textures.Length == 0) return registry.DefaultSurface;

            int resolution = data.alphamapResolution;
            if (!TerrainAlphamap.TryGetCoords(point, terrain.transform.position, data.size, resolution, out int x, out int y))
            {
                return registry.DefaultSurface;
            }

            var map = data.GetAlphamaps(x, y, 1, 1);
            int layerCount = Mathf.Min(map.GetLength(2), textures.Length);
            var weights = new float[layerCount];
            for (int i = 0; i < layerCount; i++) weights[i] = map[0, 0, i];

            int layer = TerrainAlphamap.DominantLayer(weights);
            return layer < 0 ? registry.DefaultSurface : registry.Resolve(textures[layer]);
        }

        // Caches the diffuse texture of every layer per terrain data.
        Texture[] GetTextures(TerrainData data)
        {
            if (texturesByData.TryGetValue(data, out var textures)) return textures;
            var layers = data.terrainLayers;
            textures = new Texture[layers.Length];
            for (int i = 0; i < layers.Length; i++)
            {
                textures[i] = layers[i] != null ? layers[i].diffuseTexture : null;
            }
            texturesByData.Add(data, textures);
            return textures;
        }
    }
}

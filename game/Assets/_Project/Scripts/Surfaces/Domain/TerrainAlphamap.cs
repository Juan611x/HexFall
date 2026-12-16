using UnityEngine;

namespace HexFall.Surfaces
{
    // Pure helpers for reading a terrain alphamap at a world position.
    public static class TerrainAlphamap
    {
        // Returns the index of the heaviest layer; ties go to the lowest index, empty or all-zero gives -1.
        public static int DominantLayer(float[] weights)
        {
            if (weights == null) return -1;
            int best = -1;
            float bestWeight = 0f;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i] <= bestWeight) continue;
                best = i;
                bestWeight = weights[i];
            }
            return best;
        }

        // Maps a world position to alphamap cells. Returns false when the point is outside the terrain footprint;
        // points on the far edge clamp to the last cell.
        public static bool TryGetCoords(Vector3 world, Vector3 terrainPosition, Vector3 terrainSize, int resolution, out int x, out int y)
        {
            x = -1;
            y = -1;
            if (resolution <= 0 || terrainSize.x <= 0f || terrainSize.z <= 0f) return false;

            float u = (world.x - terrainPosition.x) / terrainSize.x;
            float v = (world.z - terrainPosition.z) / terrainSize.z;
            if (u < 0f || u > 1f || v < 0f || v > 1f) return false;

            x = Mathf.Min((int)(u * resolution), resolution - 1);
            y = Mathf.Min((int)(v * resolution), resolution - 1);
            return true;
        }
    }
}

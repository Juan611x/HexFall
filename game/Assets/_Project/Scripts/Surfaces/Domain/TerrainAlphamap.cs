using UnityEngine;

namespace HexFall.Surfaces
{
    // Pure helpers for reading a terrain alphamap at a world position.
    public static class TerrainAlphamap
    {
        // Returns the index of the heaviest layer; ties go to the lowest index, empty or all-zero gives -1.
        public static int DominantLayer(float[] weights)
        {
            return -2;
        }

        // Maps a world position to alphamap cells. Returns false when the point is outside the terrain footprint;
        // points on the far edge clamp to the last cell.
        public static bool TryGetCoords(Vector3 world, Vector3 terrainPosition, Vector3 terrainSize, int resolution, out int x, out int y)
        {
            x = -1;
            y = -1;
            return true;
        }
    }
}

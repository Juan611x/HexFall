using System;
using System.Collections.Generic;
using UnityEngine;

namespace HexFall.Player
{
    // The mesh of one flame band: a patch of a sphere shell (radius a little above the orb's) so the band hugs the orb's
    // curvature instead of floating as a flat card. The patch spans an arc around the vertical axis, centred on +X
    // (FlameBands turns each renderer around Y), and a height range given as fractions of the orb height (0 = south
    // pole, 1 = north pole, so a vertex at fraction h sits at y = (2h - 1) * radius). UV: U runs across the arc
    // (0 on the low-azimuth edge, 1 on the other), V runs bottom (0) to top (1), linear in height. Rows are spaced
    // evenly in height and columns evenly in azimuth, enough of both to look round under PSX vertex snapping.
    public static class FlameBandMesh
    {
        private static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        public static Mesh Create(float radius, float arcDegrees, float minHeight, float maxHeight, int segmentsU, int segmentsV)
        {
            Validate(radius, arcDegrees, minHeight, maxHeight, segmentsU, segmentsV);

            int columns = segmentsU + 1;
            int rows = segmentsV + 1;
            var vertices = new Vector3[columns * rows];
            var normals = new Vector3[vertices.Length];
            var uv = new Vector2[vertices.Length];
            float halfArc = arcDegrees * 0.5f * Mathf.Deg2Rad;

            for (int row = 0; row < rows; row++)
            {
                float v = row / (float)segmentsV;
                float y = Mathf.Clamp(2f * Mathf.Lerp(minHeight, maxHeight, v) - 1f, -1f, 1f);
                float ring = Mathf.Sqrt(1f - y * y);
                for (int column = 0; column < columns; column++)
                {
                    float u = column / (float)segmentsU;
                    float azimuth = Mathf.Lerp(-halfArc, halfArc, u);
                    var direction = new Vector3(ring * Mathf.Cos(azimuth), y, ring * Mathf.Sin(azimuth));
                    int index = row * columns + column;
                    vertices[index] = direction * radius;
                    normals[index] = direction;
                    uv[index] = new Vector2(u, v);
                }
            }

            var triangles = new int[segmentsU * segmentsV * 6];
            int t = 0;
            for (int row = 0; row < segmentsV; row++)
            {
                for (int column = 0; column < segmentsU; column++)
                {
                    int a = row * columns + column;
                    int up = a + columns;
                    triangles[t++] = a;
                    triangles[t++] = up;
                    triangles[t++] = a + 1;
                    triangles[t++] = a + 1;
                    triangles[t++] = up;
                    triangles[t++] = up + 1;
                }
            }

            var mesh = new Mesh { name = "FlameBand" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        // One mesh per parameter set, shared by every band of every orb.
        public static Mesh GetShared(float radius, float arcDegrees, float minHeight, float maxHeight, int segmentsU, int segmentsV)
        {
            string key = string.Join("|", radius.ToString("R"), arcDegrees.ToString("R"), minHeight.ToString("R"),
                maxHeight.ToString("R"), segmentsU, segmentsV);
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

            var mesh = Create(radius, arcDegrees, minHeight, maxHeight, segmentsU, segmentsV);
            mesh.hideFlags = HideFlags.HideAndDontSave;
            Cache[key] = mesh;
            return mesh;
        }

        // Destroys every cached mesh. The cache is a static dictionary but the meshes are native objects (HideAndDontSave),
        // so without this a domain reload would drop the references and leak the meshes; in the editor it runs before
        // each assembly reload.
        public static void ClearShared()
        {
            foreach (var mesh in Cache.Values)
            {
                if (mesh == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(mesh);
                else UnityEngine.Object.DestroyImmediate(mesh);
            }
            Cache.Clear();
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void ClearBeforeReload() => UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += ClearShared;
#endif

        private static void Validate(float radius, float arcDegrees, float minHeight, float maxHeight, int segmentsU, int segmentsV)
        {
            if (!IsFinite(radius) || radius <= 0f) throw new ArgumentException("radius must be finite and > 0", nameof(radius));
            if (!IsFinite(arcDegrees) || arcDegrees <= 0f || arcDegrees >= 180f) throw new ArgumentException("arc must be in (0, 180) degrees", nameof(arcDegrees));
            if (!IsFinite(minHeight) || !IsFinite(maxHeight) || minHeight < 0f || maxHeight > 1f || minHeight >= maxHeight)
                throw new ArgumentException("height range must satisfy 0 <= min < max <= 1");
            if (segmentsU < 1 || segmentsV < 1 || segmentsU > 128 || segmentsV > 128) throw new ArgumentException("segments must be in [1, 128]");
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}

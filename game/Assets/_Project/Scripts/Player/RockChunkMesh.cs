using System;
using System.Collections.Generic;
using UnityEngine;

namespace HexFall.Player
{
    // A pure, seeded low-poly rock: an icosahedron (optionally subdivided) whose welded vertices are pushed inward by a
    // random factor and squashed along random axes, flat shaded (three own vertices and the face normal per triangle).
    // Every vertex stays inside `radius`: the displacement factors are <= 1. The same seed gives the same rock, and the
    // surface stays closed and outward-facing for any seed (the shape is star-shaped around the origin).
    //   radius       furthest a vertex may be from the centre
    //   subdivisions 0..3: 20 * 4^n triangles
    //   jitter       0..0.6: 0 is the regular shape, larger is rougher and more squashed
    public static class RockChunkMesh
    {
        public const int MaxSubdivisions = 3;
        public const float MaxJitter = 0.6f;

        public static Mesh Create(int seed, float radius = 0.5f, int subdivisions = 1, float jitter = 0.25f)
        {
            if (float.IsNaN(radius) || float.IsInfinity(radius) || radius <= 0f) throw new ArgumentOutOfRangeException(nameof(radius), "must be a finite value > 0");
            if (subdivisions < 0 || subdivisions > MaxSubdivisions) throw new ArgumentOutOfRangeException(nameof(subdivisions));
            if (float.IsNaN(jitter) || jitter < 0f || jitter > MaxJitter) throw new ArgumentOutOfRangeException(nameof(jitter));

            var random = new System.Random(seed);
            var positions = new List<Vector3>();
            var faces = new List<int[]>();
            Icosahedron(positions, faces);
            for (int s = 0; s < subdivisions; s++) Subdivide(positions, faces);

            // One displacement per welded vertex, so the surface stays closed.
            var squash = new Vector3(
                1f - jitter * (float)random.NextDouble(),
                1f - jitter * (float)random.NextDouble(),
                1f - jitter * (float)random.NextDouble());
            var shaped = new Vector3[positions.Count];
            for (int i = 0; i < shaped.Length; i++)
            {
                float factor = 1f - jitter * (float)random.NextDouble();
                var p = positions[i].normalized;
                shaped[i] = Vector3.Scale(p, squash) * (factor * radius);
            }

            var vertices = new Vector3[faces.Count * 3];
            var normals = new Vector3[vertices.Length];
            var triangles = new int[vertices.Length];
            for (int f = 0; f < faces.Count; f++)
            {
                var a = shaped[faces[f][0]];
                var b = shaped[faces[f][1]];
                var c = shaped[faces[f][2]];
                var normal = Vector3.Cross(b - a, c - a).normalized;
                vertices[f * 3] = a;
                vertices[f * 3 + 1] = b;
                vertices[f * 3 + 2] = c;
                normals[f * 3] = normals[f * 3 + 1] = normals[f * 3 + 2] = normal;
                triangles[f * 3] = f * 3;
                triangles[f * 3 + 1] = f * 3 + 1;
                triangles[f * 3 + 2] = f * 3 + 2;
            }

            var mesh = new Mesh { name = "RockChunk_" + seed };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void Icosahedron(List<Vector3> positions, List<int[]> faces)
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            positions.AddRange(new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            });
            int[][] index =
            {
                new[] { 0, 11, 5 }, new[] { 0, 5, 1 }, new[] { 0, 1, 7 }, new[] { 0, 7, 10 }, new[] { 0, 10, 11 },
                new[] { 1, 5, 9 }, new[] { 5, 11, 4 }, new[] { 11, 10, 2 }, new[] { 10, 7, 6 }, new[] { 7, 1, 8 },
                new[] { 3, 9, 4 }, new[] { 3, 4, 2 }, new[] { 3, 2, 6 }, new[] { 3, 6, 8 }, new[] { 3, 8, 9 },
                new[] { 4, 9, 5 }, new[] { 2, 4, 11 }, new[] { 6, 2, 10 }, new[] { 8, 6, 7 }, new[] { 9, 8, 1 },
            };
            faces.AddRange(index);
        }

        private static void Subdivide(List<Vector3> positions, List<int[]> faces)
        {
            var midpoints = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (midpoints.TryGetValue(key, out int existing)) return existing;
                positions.Add(((positions[a] + positions[b]) * 0.5f).normalized);
                midpoints[key] = positions.Count - 1;
                return positions.Count - 1;
            }

            var next = new List<int[]>(faces.Count * 4);
            foreach (var f in faces)
            {
                int ab = Mid(f[0], f[1]);
                int bc = Mid(f[1], f[2]);
                int ca = Mid(f[2], f[0]);
                next.Add(new[] { f[0], ab, ca });
                next.Add(new[] { f[1], bc, ab });
                next.Add(new[] { f[2], ca, bc });
                next.Add(new[] { ab, bc, ca });
            }

            faces.Clear();
            faces.AddRange(next);
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace CircuitBuilder.Gameplay
{
    /// <summary>Procedural mesh helpers: lofted bodies, noisy mountains and flat-shaded vertex-coloured meshes.</summary>
    public static class MeshKit
    {
        /// <summary>
        /// Lofts rings along Z. ring(t, a) returns the local XY point at angle a (0..2π) for t in 0..1 (tail → head);
        /// color(t, a, p) picks the vertex colour.
        /// </summary>
        public static Mesh Loft(int rings, int sides, Func<float, float> z, Func<float, float, Vector2> ring, Func<float, float, Vector3, Color> color, bool capEnds = true)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    var p2 = ring(t, a);
                    var p = new Vector3(p2.x, p2.y, z(t));
                    v.Add(p); c.Add(color(t, a, p));
                }
            }
            int row = sides + 1;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int i = r * row + s;
                    tris.AddRange(new[] { i, i + 1, i + row, i + 1, i + row + 1, i + row });
                }
            if (capEnds)
            {
                foreach (int r in new[] { 0, rings })
                {
                    int center = v.Count; float t = r / (float)rings;
                    v.Add(new Vector3(0, 0, z(t))); c.Add(color(t, 0, v[center]));
                    for (int s = 0; s < sides; s++)
                    {
                        int i = r * row + s;
                        if (r == 0) tris.AddRange(new[] { center, i + 1, i }); else tris.AddRange(new[] { center, i, i + 1 });
                    }
                }
            }
            return Build(v, c, tris, smooth: true);
        }

        /// <summary>Flat triangle fan "blade" (fins, leaves, sails) from an outline in the local plane.</summary>
        public static Mesh Polygon(IList<Vector3> outline, Color col, bool doubleSided = true)
        {
            var v = new List<Vector3>(outline); var c = new List<Color>(); var tris = new List<int>();
            foreach (var _ in outline) c.Add(col);
            for (int i = 1; i < outline.Count - 1; i++) { tris.AddRange(new[] { 0, i, i + 1 }); if (doubleSided) tris.AddRange(new[] { 0, i + 1, i }); }
            return Build(v, c, tris, smooth: false);
        }

        /// <summary>Low-poly mountain/island: a noisy cone coloured by height (e.g. sand → grass → rock → snow).</summary>
        public static Mesh Mound(int seed, int sides, int rings, float radius, float height, Func<float, float, Color> heightColor, float roughness = 0.25f)
        {
            var rng = new System.Random(seed);
            float o1 = (float)rng.NextDouble() * 100f, o2 = (float)rng.NextDouble() * 100f;
            var grid = new Vector3[rings + 1, sides];
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    float t = r / (float)rings, a = s / (float)sides * Mathf.PI * 2f;
                    float n = Mathf.PerlinNoise(Mathf.Cos(a) * 1.7f + o1, Mathf.Sin(a) * 1.7f + t * 2f + o2);
                    float rad = radius * (1f - t) * (1f + (n - 0.5f) * roughness * 2f);
                    float h = height * Mathf.Pow(Mathf.Sin(t * Mathf.PI * 0.5f), 1.4f) * (0.85f + n * 0.3f);
                    grid[r, s] = new Vector3(Mathf.Cos(a) * rad, h, Mathf.Sin(a) * rad);
                }
            var v = new List<Vector3>(); var c = new List<Color>(); var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 d)
            {
                float hgt = (a.y + b.y + d.y) / 3f / Mathf.Max(height, 0.01f);
                var normal = Vector3.Cross(b - a, d - a).normalized;
                var col = heightColor(hgt, normal.y);
                int i = v.Count; v.Add(a); v.Add(b); v.Add(d); c.Add(col); c.Add(col); c.Add(col);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }
            var top = new Vector3(0, grid[rings, 0].y, 0);
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int s2 = (s + 1) % sides;
                    var a = grid[r, s]; var b = grid[r, s2]; var d = grid[r + 1, s]; var e = grid[r + 1, s2];
                    if (r == rings - 1) { Tri(a, top, b); continue; }
                    Tri(a, d, b); Tri(b, d, e);
                }
            return Build(v, c, tris, smooth: false);
        }

        public static Mesh Build(List<Vector3> v, List<Color> c, List<int> tris, bool smooth)
        {
            var m = new Mesh();
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        public static Color Shade(Color c, float k) => new(c.r * k, c.g * k, c.b * k, 1);
    }
}

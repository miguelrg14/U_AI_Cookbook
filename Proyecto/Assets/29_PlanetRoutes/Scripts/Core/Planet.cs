// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.PlanetRoutes
{
    /// <summary> A ball covered with hexagons, and the twelve pentagons it cannot do without. Each cell has a height; below zero there is sea </summary>
    public sealed class Planet
    {
        public const float Radius = 6371f; // km
        public readonly int Count, Fine;
        public readonly Vector3[] At;
        /// <summary> Six neighbours for each cell, in order around it. The last one of a pentagon is -1 </summary>
        public readonly int[] Near;
        public readonly float[] Far, Height;
        public readonly byte[] Patch; // the face of the icosahedron where it is, to rebuild only a part of the mesh
        /// <summary> Grows each time the ground changes </summary>
        public int Version { get; private set; }

        /// <summary> Each side of the icosahedron cut in <paramref name="fine"/> parts </summary>
        public Planet(int fine = 40)
        {
            Fine = fine; float g = (1f + MathF.Sqrt(5f)) / 2f;
            Vector3[] v = { new(-1, g, 0), new(1, g, 0), new(-1, -g, 0), new(1, -g, 0), new(0, -1, g), new(0, 1, g), new(0, -1, -g), new(0, 1, -g), new(g, 0, -1), new(g, 0, 1), new(-g, 0, -1), new(-g, 0, 1) };
            int[] f = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            var known = new Dictionary<(int, int, int), int>(); var at = new List<Vector3>(); var patch = new List<byte>(); var near = new List<List<int>>();
            for (int t = 0; t < 20; t++)
            {
                Vector3 a = v[f[t * 3]], b = v[f[t * 3 + 1]], c = v[f[t * 3 + 2]]; var own = new int[(fine + 1) * (fine + 1)];
                for (int i = 0; i <= fine; i++) for (int j = 0; i + j <= fine; j++)
                {
                    var p = Vector3.Normalize(a * (fine - i - j) + b * i + c * j); var key = ((int)MathF.Round(p.X * 20000f), (int)MathF.Round(p.Y * 20000f), (int)MathF.Round(p.Z * 20000f)); int found = -1;
                    for (int x = -1; x <= 1 && found < 0; x++) for (int y = -1; y <= 1 && found < 0; y++) for (int z = -1; z <= 1 && found < 0; z++) if (known.TryGetValue((key.Item1 + x, key.Item2 + y, key.Item3 + z), out int k)) found = k;
                    if (found < 0) { found = at.Count; known[key] = found; at.Add(p); patch.Add((byte)t); near.Add(new List<int>(6)); } own[i * (fine + 1) + j] = found;
                }
                void Join(int p, int q) { if (!near[p].Contains(q)) { near[p].Add(q); near[q].Add(p); } }
                for (int i = 0; i < fine; i++) for (int j = 0; i + j < fine; j++) { int p = own[i * (fine + 1) + j], q = own[(i + 1) * (fine + 1) + j], r = own[i * (fine + 1) + j + 1]; Join(p, q); Join(q, r); Join(r, p); }
            }
            Count = at.Count; At = at.ToArray(); Patch = patch.ToArray(); Near = new int[Count * 6]; Far = new float[Count * 6]; Height = new float[Count];
            for (int i = 0; i < Count; i++)
            {
                var up = At[i]; var x = Vector3.Normalize(Vector3.Cross(MathF.Abs(up.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX, up)); var y = Vector3.Cross(up, x); var l = near[i]; l.Sort((p, q) => MathF.Atan2(Vector3.Dot(At[p], y), Vector3.Dot(At[p], x)).CompareTo(MathF.Atan2(Vector3.Dot(At[q], y), Vector3.Dot(At[q], x))));
                for (int k = 0; k < 6; k++) { Near[i * 6 + k] = k < l.Count ? l[k] : -1; if (k < l.Count) Far[i * 6 + k] = Angle(up, At[l[k]]); }
            }
        }

        public static float Angle(Vector3 a, Vector3 b) => 2f * MathF.Asin(MathF.Min(1f, (a - b).Length() * 0.5f)); // well behaved for near points, unlike the arc cosine
        public static Vector3 Between(Vector3 a, Vector3 b, float t) { float w = Angle(a, b), s = MathF.Sin(w); return s < 1e-5f ? Vector3.Normalize(a + (b - a) * t) : (a * MathF.Sin((1f - t) * w) + b * MathF.Sin(t * w)) / s; }
        public bool Sea(int cell) => Height[cell] < 0f;
        /// <summary> The width of a cell, on average </summary>
        public float Width => MathF.Sqrt(4f * MathF.PI / Count * 1.1547f);

        /// <summary> The cell where a point is, walking downhill from another one that should be near </summary>
        public int Cell(Vector3 p, int from)
        {
            float best = Vector3.Dot(p, At[from]); while (true) { int next = -1; for (int k = 0; k < 6; k++) { int n = Near[from * 6 + k]; if (n < 0) continue; float d = Vector3.Dot(p, At[n]); if (d > best) { best = d; next = n; } } if (next < 0) return from; from = next; }
        }

        // ───────────────────────────── The ground ─────────────────────────────

        public void Grow(int seed, float sea = 0.64f)
        {
            var r = new Random(seed); var shift = new Vector3((float)r.NextDouble() * 90f, (float)r.NextDouble() * 90f, (float)r.NextDouble() * 90f); var h = new float[Count];
            for (int i = 0; i < Count; i++) { var p = At[i]; var q = p + 0.35f * new Vector3(Fold(p * 2f + shift, 2), Fold(p * 2f + shift * 1.3f, 2), Fold(p * 2f + shift * 1.7f, 2)); h[i] = Fold(q * 1.35f + shift, 5); }
            var sorted = (float[])h.Clone(); Array.Sort(sorted); float level = sorted[(int)(Count * sea)], top = sorted[Count - 1] - level, low = level - sorted[0];
            for (int i = 0; i < Count; i++) { float d = h[i] - level; if (d < 0f) Height[i] = Math.Min(-0.01f, d / low); else { float ridge = 1f - MathF.Abs(Fold(At[i] * 3.1f + shift * 0.7f, 4)) * 2.6f; Height[i] = Math.Clamp(0.02f + d / top * 0.35f + MathF.Max(0f, ridge - 0.35f) * MathF.Min(1f, d / top * 3.5f) * 1.1f, 0.02f, 1f); } }
            Version++;
        }

        public void Set(int cell, float height) { Height[cell] = height; Version++; }

        static float Hash(int x, int y, int z) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + z * 2147483647 + 1274126177); h = (h ^ h >> 13) * 1274126177u; return ((h ^ h >> 16) & 0xffffff) / 8388608f - 1f; } }

        static float Noise(Vector3 p)
        {
            int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y), z = (int)MathF.Floor(p.Z); float u = p.X - x, v = p.Y - y, w = p.Z - z; u = u * u * u * (u * (u * 6 - 15) + 10); v = v * v * v * (v * (v * 6 - 15) + 10); w = w * w * w * (w * (w * 6 - 15) + 10); float s = 0f;
            for (int i = 0; i < 8; i++) s += Hash(x + (i & 1), y + (i >> 1 & 1), z + (i >> 2)) * ((i & 1) == 1 ? u : 1 - u) * ((i & 2) == 2 ? v : 1 - v) * ((i & 4) == 4 ? w : 1 - w); return s;
        }

        static float Fold(Vector3 p, int times) { float s = 0f, a = 0.5f; for (int i = 0; i < times; i++) { s += Noise(p) * a; p = p * 2.03f + new Vector3(17.3f, 9.1f, 3.7f); a *= 0.5f; } return s; }
    }
}

// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AICookbook.PlanetRoutes
{
    /// <summary> A mesh made of flat pieces, each with its colour. An alpha of zero is water </summary>
    public sealed class Shape
    {
        readonly List<Vector3> at = new List<Vector3>(), normals = new List<Vector3>(); readonly List<Color32> colors = new List<Color32>(); readonly List<Vector4> uvs = new List<Vector4>(); readonly List<int> tris = new List<int>();
        public Vector4 Uv = new Vector4(-1f, 0f, 0f, 0f);
        public int Count => at.Count;
        public void Clear() { at.Clear(); normals.Clear(); colors.Clear(); uvs.Clear(); tris.Clear(); }
        public int Point(Vector3 p, Vector3 n, Color32 c) { at.Add(p); normals.Add(n); colors.Add(c); uvs.Add(Uv); return at.Count - 1; }
        public void Tri(int a, int b, int c) { tris.Add(a); tris.Add(b); tris.Add(c); }
        public void Four(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color) { var n = Vector3.Cross(b - a, c - a).normalized; int k = Point(a, n, color); Point(b, n, color); Point(c, n, color); Point(d, n, color); Tri(k, k + 1, k + 2); Tri(k, k + 2, k + 3); }

        /// <summary> A box, narrower at the top if asked. The three ways are as long as half of it </summary>
        public void Box(Vector3 mid, Vector3 x, Vector3 y, Vector3 z, Color32 c, float top = 1f, float nose = 1f)
        {
            Vector3 P(int i, int j, int k) => mid + x * (i * (j > 0 ? top : 1f) * (k > 0 ? nose : 1f)) + y * j + z * (k * (j > 0 ? top : 1f));
            Four(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), c); Four(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), c); Four(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), c); Four(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), c); Four(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), c);
        }

        /// <summary> A band along the ground from a to b. What it carries says how far along each point is </summary>
        public void Band(IList<Vector3> points, float half, Color32 c, bool moves, float taper = 1f)
        {
            float along = 0f; for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = points[i], ahead = points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)], side = Vector3.Cross(p.normalized, ahead).normalized * (half * Mathf.Lerp(taper, 1f, i / (float)Mathf.Max(1, points.Count - 1))); if (i > 0) along += (p - points[i - 1]).magnitude;
                Uv = new Vector4(along, -1f, moves ? 1f : 0f, 0f); int k = Point(p - side, p, c); Uv.y = 1f; Point(p + side, p, c); if (i > 0) { Tri(k - 2, k, k - 1); Tri(k - 1, k, k + 1); }
            }
            Uv = new Vector4(-1f, 0f, 0f, 0f);
        }

        public void To(Mesh m) { m.Clear(); m.indexFormat = IndexFormat.UInt32; m.SetVertices(at); m.SetNormals(normals); m.SetColors(colors); m.SetUVs(0, uvs); m.SetTriangles(tris, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 3f); }
    }

    /// <summary> The planet as twenty meshes, so digging a hole only makes one or two of them again </summary>
    public sealed class Skin
    {
        readonly Planet planet; readonly Mesh[] patches = new Mesh[20]; readonly List<int>[] cells = new List<int>[20]; readonly bool[] old = new bool[20]; readonly Shape shape = new Shape(); readonly Vector3[] at; int[] order; float most = 1f;
        public Mesh[] Patches => patches;

        public Skin(Planet planet) { this.planet = planet; at = new Vector3[planet.Count]; for (int i = 0; i < at.Length; i++) at[i] = View(planet.At[i]); for (int i = 0; i < 20; i++) { cells[i] = new List<int>(); patches[i] = new Mesh { hideFlags = HideFlags.HideAndDontSave }; } for (int i = 0; i < planet.Count; i++) cells[planet.Patch[i]].Add(i); All(); }
        public static Vector3 View(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
        public void Dispose() { foreach (var m in patches) Object.Destroy(m); }
        public void All() { for (int i = 0; i < 20; i++) old[i] = true; }
        public void Touch(int cell) { old[planet.Patch[cell]] = true; for (int k = 0; k < 6; k++) { int n = planet.Near[cell * 6 + k]; if (n >= 0) old[planet.Patch[n]] = true; } }
        /// <summary> Which cells the search looked at, and in which place </summary>
        public void Looked(int[] order, int count) { this.order = order; most = Mathf.Max(1, count); All(); }

        public static float Ground(float height) => height < 0f ? 1f : 1.004f + height * 0.1f;

        static Color Land(float h, float g, float cold)
        {
            Color sand = new Color(0.86f, 0.77f, 0.55f), grass = new Color(0.45f, 0.66f, 0.3f), wood = new Color(0.27f, 0.47f, 0.24f), rock = new Color(0.52f, 0.46f, 0.42f), snow = new Color(0.94f, 0.96f, 1f);
            var c = h < 0.035f ? sand : Color.Lerp(grass, wood, Mathf.Clamp01((h - 0.06f) * 7f + (g - 0.5f) * 0.7f)); c = Color.Lerp(c, rock, Mathf.Clamp01((h - 0.3f) * 6f)); c = Color.Lerp(c, snow, Mathf.Clamp01((h - 0.56f) * 7f)); c = Color.Lerp(c, snow, Mathf.Clamp01((cold - 0.86f) * 14f + (g - 0.5f))); return c * (0.92f + 0.14f * g);
        }

        static Color32 Water(float depth) { var c = depth < 0.12f ? Color.Lerp(new Color(0.36f, 0.75f, 0.76f), new Color(0.13f, 0.48f, 0.67f), depth / 0.12f) : Color.Lerp(new Color(0.13f, 0.48f, 0.67f), new Color(0.06f, 0.2f, 0.42f), (depth - 0.12f) / 0.6f); c.a = 0f; return c; }

        public void Update()
        {
            for (int t = 0; t < 20; t++)
            {
                if (!old[t]) continue; old[t] = false; shape.Clear();
                foreach (int i in cells[t])
                {
                    var up = at[i]; float h = planet.Height[i], r = Ground(h); bool sea = h < 0f; int n = planet.Near[i * 6 + 5] < 0 ? 5 : 6; float g = Mathf.Repeat(Mathf.Sin(i * 12.9898f) * 43758.547f, 1f); Color32 c = sea ? Water(-h) : (Color32)Land(h, g, Mathf.Abs(up.y)); shape.Uv = new Vector4(order == null || order[i] < 0 ? -1f : order[i] / most, 0f, 0f, 0f); int mid = shape.Point(up * r, up, c), first = shape.Count;
                    for (int k = 0; k < n; k++) { int a = planet.Near[i * 6 + k], b = planet.Near[i * 6 + (k + 1) % n]; var corner = (up + at[a] + at[b]).normalized; if (sea) { float ha = planet.Height[a], hb = planet.Height[b]; c = Water(ha >= 0f || hb >= 0f ? 0f : -(h + ha + hb) / 3f); } shape.Point(corner * r, up, c); }
                    for (int k = 0; k < n; k++) shape.Tri(mid, first + k, first + (k + 1) % n); if (sea) continue;
                    for (int k = 0; k < n; k++) { int a = planet.Near[i * 6 + k]; float low = Ground(planet.Height[a]); if (low >= r - 1e-4f) continue; Vector3 p = (up + at[planet.Near[i * 6 + (k + n - 1) % n]] + at[a]).normalized, q = (up + at[a] + at[planet.Near[i * 6 + (k + 1) % n]]).normalized; if (planet.Height[a] < 0f) low -= 0.004f; shape.Four(p * low, q * low, q * r, p * r, (Color)c * 0.8f + new Color(0.03f, 0.01f, 0f, 1f)); }
                }
                shape.To(patches[t]);
            }
        }
    }
}

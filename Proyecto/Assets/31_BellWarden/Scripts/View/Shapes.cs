// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.BellWarden
{
    /// <summary> A paint: colour, how much like metal it is and how much it shines by itself </summary>
    public readonly struct Paint
    {
        public readonly Color Colour;
        public readonly float Metal, Shine;
        public Paint(int hex, float metal = 0f, float shine = 0f)
        {
            Colour = new Color((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f).linear;
            Metal = metal; Shine = shine;
        }
        public Paint(Color linear, float metal, float shine) { Colour = linear; Metal = metal; Shine = shine; }
        public Paint Times(float k) => new Paint(Colour * k, Metal, Shine);
    }

    /// <summary> Meshes made of turned profiles, rounded blocks and tubes, with smooth sides and hard edges </summary>
    public sealed class Shapes
    {
        readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
        readonly List<Color> colours = new List<Color>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> triangles = new List<int>();

        /// <summary> Where the next shapes go </summary>
        public Matrix4x4 At = Matrix4x4.identity;

        public Shapes Place(Vector3 position, Vector3 turn = default) { At = Matrix4x4.TRS(position, Quaternion.Euler(turn), Vector3.one); return this; }

        int Vertex(Vector3 p, Vector3 n, Paint paint)
        {
            points.Add(At.MultiplyPoint3x4(p));
            normals.Add(At.MultiplyVector(n).normalized);
            colours.Add(paint.Colour);
            uvs.Add(new Vector2(paint.Metal, paint.Shine));
            return points.Count - 1;
        }

        void Grid(int first, int across, int rows)
        {
            for (int r = 0; r < rows - 1; r++)
                for (int c = 0; c < across - 1; c++)
                {
                    int a = first + r * across + c, b = a + 1, d = a + across, e = d + 1;
                    triangles.Add(a); triangles.Add(d); triangles.Add(e);
                    triangles.Add(a); triangles.Add(e); triangles.Add(b);
                }
        }

        /// <summary>
        ///     A profile of (radius, height) points turned round the vertical. Each stretch of the profile keeps its own
        ///     normals, so that bands and lips stay sharp. From and to are angles in degrees, 0 to the front.
        /// </summary>
        public Shapes Turn(Paint paint, Vector2[] profile, int sides = 20, float from = 0f, float to = 360f, float deep = 1f)
        {
            for (int i = 0; i < profile.Length - 1; i++)
            {
                Vector2 a = profile[i], b = profile[i + 1], d = b - a;
                var slope = new Vector2(d.y, -d.x).normalized;
                int first = points.Count;
                for (int row = 0; row < 2; row++)
                {
                    Vector2 p = row == 0 ? a : b;
                    for (int s = 0; s <= sides; s++)
                    {
                        float angle = Mathf.Lerp(from, to, s / (float)sides) * Mathf.Deg2Rad, x = Mathf.Sin(angle), z = Mathf.Cos(angle);
                        Vertex(new Vector3(x * p.x, p.y, z * p.x * deep), new Vector3(x * slope.x, slope.y, z * slope.x / deep), paint);
                    }
                }
                Grid(first, sides + 1, 2);
            }
            return this;
        }

        /// <summary> A rounded block: an ellipsoid at roundness 1, squarer the nearer to 0 </summary>
        public Shapes Blob(Paint paint, Vector3 centre, Vector3 radii, float roundness = 1f, int sides = 14, int rows = 10, float taper = 0f)
        {
            float P(float v) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), roundness);
            float N(float v) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), 2f - roundness);
            int first = points.Count;
            for (int r = 0; r <= rows; r++)
            {
                float v = Mathf.Lerp(-Mathf.PI / 2f, Mathf.PI / 2f, r / (float)rows), cv = Mathf.Cos(v), sv = Mathf.Sin(v);
                for (int s = 0; s <= sides; s++)
                {
                    float u = s * Mathf.PI * 2f / sides, cu = Mathf.Cos(u), su = Mathf.Sin(u);
                    var p = new Vector3(P(cv) * P(su) * radii.x, P(sv) * radii.y, P(cv) * P(cu) * radii.z);
                    float wide = 1f + taper * p.y / radii.y;
                    p.x *= wide; p.z *= wide;
                    var n = new Vector3(N(cv) * N(su) / radii.x, N(sv) / radii.y, N(cv) * N(cu) / radii.z);
                    if (n.sqrMagnitude < 1e-6f) n = new Vector3(0f, sv, 0f);
                    Vertex(centre + p, n, paint);
                }
            }
            Grid(first, sides + 1, rows + 1);
            return this;
        }

        /// <summary> A round bar from a to b, thicker or thinner at each end, with its ends closed </summary>
        public Shapes Tube(Paint paint, Vector3 a, Vector3 b, float ra, float rb, int sides = 10)
        {
            Vector3 along = (b - a).normalized, x = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized, y = Vector3.Cross(along, x);
            int first = points.Count;
            for (int row = 0; row < 2; row++)
                for (int s = 0; s <= sides; s++)
                {
                    float u = s * Mathf.PI * 2f / sides;
                    Vector3 n = x * Mathf.Cos(u) + y * Mathf.Sin(u);
                    Vertex((row == 0 ? a : b) + n * (row == 0 ? ra : rb), n, paint);
                }
            Grid(first, sides + 1, 2);
            for (int end = 0; end < 2; end++)
            {
                int centre = Vertex(end == 0 ? a : b, end == 0 ? -along : along, paint);
                for (int s = 0; s < sides; s++)
                {
                    float u = s * Mathf.PI * 2f / sides, v = (s + 1) * Mathf.PI * 2f / sides;
                    Vector3 p = (end == 0 ? a : b), n = end == 0 ? -along : along;
                    float r = end == 0 ? ra : rb;
                    int i = Vertex(p + (x * Mathf.Cos(u) + y * Mathf.Sin(u)) * r, n, paint), j = Vertex(p + (x * Mathf.Cos(v) + y * Mathf.Sin(v)) * r, n, paint);
                    triangles.Add(centre); triangles.Add(i); triangles.Add(j);
                }
            }
            return this;
        }

        /// <summary> A flat four-sided plate, seen from both sides </summary>
        public Shapes Plate(Paint paint, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int i = Vertex(a, n, paint), j = Vertex(b, n, paint), k = Vertex(c, n, paint), l = Vertex(d, n, paint);
            triangles.Add(i); triangles.Add(j); triangles.Add(k);
            triangles.Add(i); triangles.Add(k); triangles.Add(l);
            return this;
        }

        public Mesh Mesh(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            if (points.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetColors(colours);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            points.Clear(); normals.Clear(); colours.Clear(); uvs.Clear(); triangles.Clear();
            At = Matrix4x4.identity;
            return mesh;
        }

        /// <summary> A new object that shows what has been built </summary>
        public Transform Part(string name, Transform parent, Material material, Vector3 at = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = Mesh(name);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        public static Vector2[] Profile(params float[] pairs)
        {
            var p = new Vector2[pairs.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(pairs[i * 2], pairs[i * 2 + 1]);
            return p;
        }
    }
}

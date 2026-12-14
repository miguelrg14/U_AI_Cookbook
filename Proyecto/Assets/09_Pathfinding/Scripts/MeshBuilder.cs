// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AICookbook.Pathfinding
{
    /// <summary>
    ///     Builds flat-shaded meshes with vertex colours out of triangles, boxes and prisms. Every triangle has its own
    ///     vertices, so each face keeps one normal and one colour: the low-poly look of the demo.
    ///     Faces are turned to point away from a given centre, so shapes can be described without caring about winding.
    /// </summary>
    public class MeshBuilder
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<int> triangles = new List<int>();

        public int VertexCount => vertices.Count;

        /// <summary> Triangle facing away from <paramref name="inside"/>. The colour is in gamma space. </summary>
        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 inside, Color color)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            // Unity draws the side where the corners go clockwise; that side's normal is Cross(b - a, c - a)
            if (Vector3.Dot(normal, (a + b + c) / 3f - inside) < 0f)
            {
                (b, c) = (c, b);
                normal = -normal;
            }
            normal.Normalize();
            Color linear = color.linear;
            int start = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            for (int i = 0; i < 3; i++)
            {
                normals.Add(normal);
                colors.Add(linear);
                triangles.Add(start + i);
            }
        }

        /// <summary> Triangle facing up </summary>
        public void TriangleUp(Vector3 a, Vector3 b, Vector3 c, Color color) => Triangle(a, b, c, (a + b + c) / 3f - Vector3.up, color);

        /// <summary> Quad a-b-c-d (in order around it) facing away from <paramref name="inside"/> </summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside, Color color)
        {
            Triangle(a, b, c, inside, color);
            Triangle(a, c, d, inside, color);
        }

        /// <summary> Box standing on <paramref name="bottom"/>, turned <paramref name="angle"/> degrees around the vertical </summary>
        public void Box(Vector3 bottom, Vector3 size, float angle, Color color, float topShrink = 0f)
        {
            Quaternion rotation = Quaternion.Euler(0f, angle, 0f);
            Vector3 half = size * 0.5f;
            var low = new Vector3[4];
            var high = new Vector3[4];
            Vector2[] corners = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
            for (int i = 0; i < 4; i++)
            {
                low[i] = bottom + rotation * new Vector3(corners[i].x * half.x, 0f, corners[i].y * half.z);
                high[i] = bottom + rotation * new Vector3(corners[i].x * (half.x - topShrink), size.y, corners[i].y * (half.z - topShrink));
            }
            Vector3 inside = bottom + Vector3.up * size.y * 0.5f;
            Quad(high[0], high[1], high[2], high[3], inside, color);
            Quad(low[0], low[1], low[2], low[3], inside, color * 0.6f);
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                Quad(low[i], low[j], high[j], high[i], inside, color);
            }
        }

        /// <summary> Box from <paramref name="from"/> to <paramref name="to"/> (the middle of its bottom face at each end) </summary>
        public void Beam(Vector3 from, Vector3 to, float width, float thickness, Color color)
        {
            Vector3 along = to - from;
            Vector3 side = Vector3.Cross(Vector3.up, along).normalized * (width * 0.5f);
            Vector3 up = Vector3.Cross(along, side).normalized * thickness;
            Vector3[] low = { from - side, from + side, to + side, to - side };
            Vector3[] high = { low[0] + up, low[1] + up, low[2] + up, low[3] + up };
            Vector3 inside = (from + to) * 0.5f + up * 0.5f;
            Quad(high[0], high[1], high[2], high[3], inside, color);
            Quad(low[0], low[1], low[2], low[3], inside, color * 0.6f);
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                Quad(low[i], low[j], high[j], high[i], inside, color);
            }
        }

        /// <summary> Prism (or cone, with a top radius of 0) standing on <paramref name="bottom"/> </summary>
        public void Prism(Vector3 bottom, float radiusBottom, float radiusTop, float height, int sides, float angle, Color color)
        {
            Vector3 top = bottom + Vector3.up * height;
            Vector3 inside = bottom + Vector3.up * height * 0.5f;
            for (int i = 0; i < sides; i++)
            {
                float a0 = (angle + 360f * i / sides) * Mathf.Deg2Rad, a1 = (angle + 360f * (i + 1) / sides) * Mathf.Deg2Rad;
                var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 b0 = bottom + d0 * radiusBottom, b1 = bottom + d1 * radiusBottom;
                Vector3 t0 = top + d0 * radiusTop, t1 = top + d1 * radiusTop;
                if (radiusTop > 1e-4f)
                {
                    Quad(b0, b1, t1, t0, inside, color);
                    Triangle(top, t0, t1, inside, color);
                }
                else
                {
                    Triangle(b0, b1, top, inside, color);
                }
                Triangle(bottom, b1, b0, inside, color * 0.6f);
            }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}

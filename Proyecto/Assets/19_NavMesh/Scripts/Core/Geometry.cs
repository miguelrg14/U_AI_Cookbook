// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.NavMesh
{
    /// <summary> The small 2D geometry the navigation mesh is built from </summary>
    public static class Geometry
    {
        public const float Epsilon = 1e-5f;

        /// <summary> Twice the signed area of the triangle: positive when c is to the left of a→b </summary>
        public static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

        public static float SignedArea(IReadOnlyList<Vector2> polygon)
        {
            float area = 0f;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Count];
                area += a.X * b.Y - b.X * a.Y;
            }
            return area * 0.5f;
        }

        public static bool IsConvex(IReadOnlyList<Vector2> polygon)
        {
            for (int i = 0; i < polygon.Count; i++)
                if (Cross(polygon[i], polygon[(i + 1) % polygon.Count], polygon[(i + 2) % polygon.Count]) < -Epsilon) return false;
            return true;
        }

        /// <summary> Inside or on the edge of a counter-clockwise convex polygon </summary>
        public static bool InConvex(IReadOnlyList<Vector2> polygon, Vector2 p, float tolerance = Epsilon)
        {
            for (int i = 0; i < polygon.Count; i++)
                if (Cross(polygon[i], polygon[(i + 1) % polygon.Count], p) < -tolerance) return false;
            return true;
        }

        /// <summary> Inside or on the edge of the counter-clockwise triangle a, b, c </summary>
        public static bool InTriangle(Vector2 a, Vector2 b, Vector2 c, Vector2 p) =>
            Cross(a, b, p) >= -Epsilon && Cross(b, c, p) >= -Epsilon && Cross(c, a, p) >= -Epsilon;

        /// <summary> Do segments ab and cd cross at a point inside both (touching at an end does not count)? </summary>
        public static bool ProperlyIntersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float d1 = Cross(a, b, c), d2 = Cross(a, b, d), d3 = Cross(c, d, a), d4 = Cross(c, d, b);
            return (d1 > Epsilon && d2 < -Epsilon || d1 < -Epsilon && d2 > Epsilon) &&
                   (d3 > Epsilon && d4 < -Epsilon || d3 < -Epsilon && d4 > Epsilon);
        }

        /// <summary>
        ///     Grow a counter-clockwise convex polygon by <paramref name="radius"/>, so a point agent can stand anywhere
        ///     outside it: each edge moves out by the radius, and corners sharper than 60° are cut by a line tangent to the
        ///     rounded corner instead of running out to a long spike
        /// </summary>
        public static List<Vector2> Inflate(IReadOnlyList<Vector2> polygon, float radius)
        {
            var result = new List<Vector2>();
            int n = polygon.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 prev = polygon[(i + n - 1) % n], v = polygon[i], next = polygon[(i + 1) % n];
                Vector2 d1 = Vector2.Normalize(v - prev), d2 = Vector2.Normalize(next - v);
                Vector2 n1 = new Vector2(d1.Y, -d1.X), n2 = new Vector2(d2.Y, -d2.X);
                Vector2 bisector = Vector2.Normalize(n1 + n2);
                float turn = MathF.Acos(Math.Clamp(Vector2.Dot(d1, d2), -1f, 1f));
                if (turn <= MathF.PI / 3f)
                {
                    // Where the two moved edges meet
                    result.Add(v + bisector * (radius / Vector2.Dot(bisector, n1)));
                    continue;
                }
                // Where each moved edge meets the line tangent to the corner's circle
                float t1 = radius * (1f - Vector2.Dot(n1, bisector)) / Vector2.Dot(d1, bisector);
                float t2 = radius * (1f - Vector2.Dot(n2, bisector)) / Vector2.Dot(d2, bisector);
                result.Add(v + radius * n1 + t1 * d1);
                result.Add(v + radius * n2 + t2 * d2);
            }
            return result;
        }

        /// <summary> Separating axis test between two convex polygons, with a margin </summary>
        public static bool ConvexOverlap(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b, float margin = 0f)
        {
            return !Separated(a, b, margin) && !Separated(b, a, margin);

            static bool Separated(IReadOnlyList<Vector2> p, IReadOnlyList<Vector2> q, float margin)
            {
                for (int i = 0; i < p.Count; i++)
                {
                    Vector2 e = p[(i + 1) % p.Count] - p[i];
                    Vector2 axis = Vector2.Normalize(new Vector2(e.Y, -e.X));
                    float pMax = float.MinValue, qMin = float.MaxValue;
                    foreach (Vector2 v in p) pMax = Math.Max(pMax, Vector2.Dot(v, axis));
                    foreach (Vector2 v in q) qMin = Math.Min(qMin, Vector2.Dot(v, axis));
                    if (qMin > pMax + margin) return true;
                }
                return false;
            }
        }

        public static float PathLength(IReadOnlyList<Vector2> path)
        {
            float length = 0f;
            for (int i = 1; i < path.Count; i++) length += Vector2.Distance(path[i - 1], path[i]);
            return length;
        }

        public static Vector2 ClosestOnSegment(Vector2 a, Vector2 b, Vector2 p)
        {
            Vector2 ab = b - a;
            float t = Math.Clamp(Vector2.Dot(p - a, ab) / Math.Max(ab.LengthSquared(), Epsilon), 0f, 1f);
            return a + ab * t;
        }
    }
}

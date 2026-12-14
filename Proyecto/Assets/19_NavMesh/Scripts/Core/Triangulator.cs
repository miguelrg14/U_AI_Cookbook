// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.NavMesh
{
    /// <summary>
    ///     Splits the free space (an outer boundary with holes in it) into triangles, then merges them into convex
    ///     polygons.
    ///     <list type="bullet">
    ///         <item>Each hole is joined to the boundary by a bridge to a vertex it can see, which turns the area into a
    ///         single polygon that runs round the boundary, out along the bridge, round the hole and back</item>
    ///         <item>Ear clipping: a corner of the polygon whose triangle has no other vertex inside it is an "ear"; cut
    ///         it off, and repeat until one triangle is left</item>
    ///         <item>Hertel–Mehlhorn: remove the edge between two neighbouring polygons whenever what is left is still
    ///         convex. The result has at most four times as many polygons as the fewest possible</item>
    ///     </list>
    /// </summary>
    public static class Triangulator
    {
        /// <summary>
        ///     Triangles of the area inside <paramref name="outer"/> (counter-clockwise) and outside every hole
        ///     (counter-clockwise too; they are reversed here). Holes must lie strictly inside the boundary and apart from
        ///     each other. Returns the vertices, and the triangles as triples of indices into them, counter-clockwise
        /// </summary>
        public static (List<Vector2> vertices, List<int[]> triangles) Triangulate(IReadOnlyList<Vector2> outer, IReadOnlyList<IReadOnlyList<Vector2>> holes)
        {
            var vertices = new List<Vector2>(outer);
            var polygon = new List<int>();
            for (int i = 0; i < outer.Count; i++) polygon.Add(i);

            // Holes go in clockwise, and the one reaching furthest right is bridged first
            var holeLoops = new List<List<int>>();
            foreach (IReadOnlyList<Vector2> hole in holes)
            {
                var loop = new List<int>();
                for (int i = hole.Count - 1; i >= 0; i--)
                {
                    loop.Add(vertices.Count);
                    vertices.Add(hole[i]);
                }
                holeLoops.Add(loop);
            }
            holeLoops.Sort((a, b) => MaxX(vertices, b).CompareTo(MaxX(vertices, a)));
            foreach (List<int> loop in holeLoops) Bridge(vertices, polygon, loop);

            return (vertices, EarClip(vertices, polygon));
        }

        static float MaxX(List<Vector2> vertices, List<int> loop)
        {
            float max = float.MinValue;
            foreach (int i in loop) max = Math.Max(max, vertices[i].X);
            return max;
        }

        /// <summary>
        ///     Joins a hole to the polygon: from the hole's rightmost vertex M, look right for the nearest edge, and
        ///     pick the polygon vertex on that side M can see (Eberly's method)
        /// </summary>
        static void Bridge(List<Vector2> vertices, List<int> polygon, List<int> hole)
        {
            int start = 0;
            for (int i = 1; i < hole.Count; i++)
                if (vertices[hole[i]].X > vertices[hole[start]].X) start = i;
            Vector2 m = vertices[hole[start]];

            // The nearest edge crossed by the ray going right from M
            float nearest = float.MaxValue;
            int hitEdge = -1;
            Vector2 hit = default;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 a = vertices[polygon[i]], b = vertices[polygon[(i + 1) % polygon.Count]];
                // Only edges going up: the free space is on the left of every edge, so those are the ones M sees from inside
                if (!(a.Y <= m.Y && b.Y >= m.Y) || Math.Abs(a.Y - b.Y) < Geometry.Epsilon) continue;
                float t = (m.Y - a.Y) / (b.Y - a.Y);
                float x = a.X + t * (b.X - a.X);
                if (x < m.X - Geometry.Epsilon || x >= nearest) continue;
                nearest = x;
                hitEdge = i;
                hit = new Vector2(x, m.Y);
            }
            if (hitEdge < 0) throw new InvalidOperationException("A hole is not inside the boundary");

            // Candidate: the end of that edge furthest right
            int ia = (hitEdge) % polygon.Count, ib = (hitEdge + 1) % polygon.Count;
            int candidate = vertices[polygon[ia]].X > vertices[polygon[ib]].X ? ia : ib;
            Vector2 p = vertices[polygon[candidate]];

            // If a reflex vertex lies inside the triangle M, hit, P, it would block the view: take the one whose
            // direction from M is closest to the ray instead
            if (Vector2.Distance(hit, p) > Geometry.Epsilon)
            {
                Vector2 t1 = m, t2 = hit, t3 = p;
                if (Geometry.Cross(t1, t2, t3) < 0f) (t2, t3) = (t3, t2);
                float bestAngle = float.MaxValue;
                float bestDistance = float.MaxValue;
                for (int i = 0; i < polygon.Count; i++)
                {
                    Vector2 v = vertices[polygon[i]];
                    if (i == candidate || v.X < m.X) continue;
                    Vector2 prev = vertices[polygon[(i + polygon.Count - 1) % polygon.Count]], next = vertices[polygon[(i + 1) % polygon.Count]];
                    bool reflex = Geometry.Cross(prev, v, next) <= 0f;
                    if (!reflex || !Geometry.InTriangle(t1, t2, t3, v)) continue;
                    Vector2 d = v - m;
                    float angle = MathF.Atan2(Math.Abs(d.Y), d.X);
                    float distance = d.Length();
                    if (angle < bestAngle - Geometry.Epsilon || Math.Abs(angle - bestAngle) <= Geometry.Epsilon && distance < bestDistance)
                    {
                        bestAngle = angle;
                        bestDistance = distance;
                        candidate = i;
                    }
                }
            }

            // Splice: ... P, M, the rest of the hole, M, P, ...
            var spliced = new List<int>(polygon.Count + hole.Count + 2);
            for (int i = 0; i <= candidate; i++) spliced.Add(polygon[i]);
            for (int k = 0; k <= hole.Count; k++) spliced.Add(hole[(start + k) % hole.Count]);
            spliced.Add(polygon[candidate]);
            for (int i = candidate + 1; i < polygon.Count; i++) spliced.Add(polygon[i]);
            polygon.Clear();
            polygon.AddRange(spliced);
        }

        /// <summary> Ear clipping of a counter-clockwise polygon (which may touch itself along bridges) </summary>
        static List<int[]> EarClip(List<Vector2> vertices, List<int> polygon)
        {
            var triangles = new List<int[]>();
            var remaining = new List<int>(polygon);
            int guard = 0;
            while (remaining.Count > 3 && guard++ < 100000)
            {
                bool clipped = false;
                for (int i = 0; i < remaining.Count; i++)
                {
                    int ip = remaining[(i + remaining.Count - 1) % remaining.Count], ic = remaining[i], inx = remaining[(i + 1) % remaining.Count];
                    if (IsEar(vertices, remaining, ip, ic, inx))
                    {
                        triangles.Add(new[] { ip, ic, inx });
                        remaining.RemoveAt(i);
                        clipped = true;
                        break;
                    }
                }
                if (clipped) continue;
                // Nothing clean to cut (rounding at a bridge): drop a degenerate corner and go on
                int worst = 0;
                float smallest = float.MaxValue;
                for (int i = 0; i < remaining.Count; i++)
                {
                    float area = Math.Abs(Geometry.Cross(vertices[remaining[(i + remaining.Count - 1) % remaining.Count]], vertices[remaining[i]], vertices[remaining[(i + 1) % remaining.Count]]));
                    if (area < smallest)
                    {
                        smallest = area;
                        worst = i;
                    }
                }
                remaining.RemoveAt(worst);
            }
            if (remaining.Count == 3 && Geometry.Cross(vertices[remaining[0]], vertices[remaining[1]], vertices[remaining[2]]) > Geometry.Epsilon)
                triangles.Add(remaining.ToArray());
            return triangles;
        }

        static bool IsEar(List<Vector2> vertices, List<int> remaining, int ip, int ic, int inx)
        {
            Vector2 a = vertices[ip], b = vertices[ic], c = vertices[inx];
            if (Geometry.Cross(a, b, c) <= Geometry.Epsilon) return false; // reflex or flat
            foreach (int k in remaining)
            {
                if (k == ip || k == ic || k == inx) continue;
                Vector2 p = vertices[k];
                // The same point again (a bridge end) doesn't count
                if (p == a || p == b || p == c) continue;
                if (Geometry.InTriangle(a, b, c, p)) return false;
            }
            return true;
        }

        /// <summary>
        ///     Lawson's edge flips: wherever two triangles share an edge and the far corner of one lies inside the other's
        ///     circumcircle, swap the edge for the other diagonal. Edges of the boundary and of the obstacles belong to a
        ///     single triangle, so they never flip. The result is the constrained Delaunay triangulation: no slivers that
        ///     can be avoided, so the edges between triangles are short and the paths across them more direct.
        ///     Returns how many edges were flipped
        /// </summary>
        public static int MakeDelaunay(List<Vector2> vertices, List<int[]> triangles)
        {
            int flips = 0;
            bool flipped = true;
            for (int round = 0; flipped && round < 1000; round++)
            {
                flipped = false;
                var owner = new Dictionary<(int, int), int>();
                for (int t = 0; t < triangles.Count; t++)
                    for (int k = 0; k < 3; k++)
                        owner[(triangles[t][k], triangles[t][(k + 1) % 3])] = t;

                for (int t = 0; t < triangles.Count && !flipped; t++)
                {
                    for (int k = 0; k < 3 && !flipped; k++)
                    {
                        int a = triangles[t][k], b = triangles[t][(k + 1) % 3], c = triangles[t][(k + 2) % 3];
                        if (!owner.TryGetValue((b, a), out int u)) continue; // a constraint: nobody on the other side
                        int d = -1;
                        for (int m = 0; m < 3; m++)
                            if (triangles[u][m] != a && triangles[u][m] != b) d = triangles[u][m];
                        if (d < 0 || !InCircle(vertices[a], vertices[b], vertices[c], vertices[d])) continue;
                        // The quad a, d, b, c must be convex for the other diagonal to lie inside it
                        if (Geometry.Cross(vertices[a], vertices[d], vertices[c]) <= Geometry.Epsilon) continue;
                        if (Geometry.Cross(vertices[d], vertices[b], vertices[c]) <= Geometry.Epsilon) continue;
                        triangles[t] = new[] { a, d, c };
                        triangles[u] = new[] { d, b, c };
                        flips++;
                        flipped = true;
                    }
                }
            }
            return flips;
        }

        /// <summary> Is d strictly inside the circle through the counter-clockwise triangle a, b, c? </summary>
        static bool InCircle(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            double ax = a.X - d.X, ay = a.Y - d.Y, bx = b.X - d.X, by = b.Y - d.Y, cx = c.X - d.X, cy = c.Y - d.Y;
            double det = (ax * ax + ay * ay) * (bx * cy - cx * by) - (bx * bx + by * by) * (ax * cy - cx * ay) + (cx * cx + cy * cy) * (ax * by - bx * ay);
            return det > 1e-6;
        }

        /// <summary>
        ///     Hertel–Mehlhorn: merge neighbouring convex polygons across their shared edge while the result stays convex.
        ///     Polygons are counter-clockwise lists of vertex indices
        /// </summary>
        public static List<List<int>> MergeConvex(List<Vector2> vertices, List<int[]> triangles)
        {
            var polygons = new List<List<int>>();
            foreach (int[] t in triangles) polygons.Add(new List<int>(t));
            bool merged = true;
            while (merged)
            {
                merged = false;
                for (int i = 0; i < polygons.Count && !merged; i++)
                {
                    for (int j = i + 1; j < polygons.Count && !merged; j++)
                    {
                        List<int> joined = Join(polygons[i], polygons[j]);
                        if (joined == null || !Convex(vertices, joined)) continue;
                        polygons[i] = joined;
                        polygons.RemoveAt(j);
                        merged = true;
                    }
                }
            }
            return polygons;
        }

        /// <summary> The two polygons glued along a shared edge, or null if they share none </summary>
        static List<int> Join(List<int> p, List<int> q)
        {
            for (int i = 0; i < p.Count; i++)
            {
                int a = p[i], b = p[(i + 1) % p.Count];
                // q runs the shared edge the other way: b then a
                for (int j = 0; j < q.Count; j++)
                {
                    if (q[j] != b || q[(j + 1) % q.Count] != a) continue;
                    var result = new List<int>();
                    // p from b round to a, then q from a's successor round to b's predecessor
                    for (int k = 0; k < p.Count; k++) result.Add(p[(i + 1 + k) % p.Count]);
                    for (int k = 2; k < q.Count; k++) result.Add(q[(j + k) % q.Count]);
                    return result;
                }
            }
            return null;
        }

        static bool Convex(List<Vector2> vertices, List<int> polygon)
        {
            var points = new List<Vector2>(polygon.Count);
            foreach (int i in polygon) points.Add(vertices[i]);
            return Geometry.IsConvex(points);
        }
    }
}

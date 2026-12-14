// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.NavMesh
{
    /// <summary> A shared edge between two polygons of the mesh, seen from the polygon it is left from </summary>
    public struct Portal
    {
        public Vector2 Left, Right;
    }

    /// <summary> A path through the mesh: the polygons it crosses, the portals between them, and the points to walk </summary>
    public class MeshPath
    {
        public readonly List<int> Polygons = new List<int>();
        public readonly List<Portal> Portals = new List<Portal>();
        /// <summary> Through the middle of each portal: what a path over the polygons looks like before smoothing </summary>
        public readonly List<Vector2> Midpoints = new List<Vector2>();
        /// <summary> Pulled tight with the funnel algorithm: the shortest way along the same polygons </summary>
        public readonly List<Vector2> Points = new List<Vector2>();
        public bool Found;
        public int Expanded;
        /// <summary> The guess of the walked distance the search that found it used </summary>
        public NavigationMesh.Entry Rule;
        public float Length => Geometry.PathLength(Points);
        public float MidpointLength => Geometry.PathLength(Midpoints);
    }

    /// <summary>
    ///     A navigation mesh over a rectangular floor with convex obstacles. The obstacles are grown by the agent's
    ///     radius first, so the agent can be treated as a point and the mesh as the exact space its centre may be in;
    ///     the free space is split into triangles and those are merged into convex polygons (<see cref="Triangulator"/>).
    ///     Inside a convex polygon any two points see each other, so a path only has to say which polygons to cross:
    ///     A* finds that over the polygon graph, and the funnel algorithm pulls the line through their shared edges tight.
    /// </summary>
    public class NavigationMesh
    {
        public readonly List<Vector2> Vertices;
        public readonly List<int[]> Triangles;
        public readonly List<List<int>> Polygons;
        /// <summary> The obstacles as the agent's centre sees them: grown by its radius </summary>
        public readonly List<List<Vector2>> Inflated = new List<List<Vector2>>();
        public readonly List<Vector2> Boundary;
        public readonly float Radius;
        public readonly float BuildMilliseconds;
        /// <summary> Edges flipped to make the triangulation Delaunay </summary>
        public readonly int Flips;

        /// <summary> For each polygon, its neighbours and the shared edge (as vertex indices, in the polygon's order) </summary>
        readonly List<List<(int neighbour, int a, int b)>> links = new List<List<(int, int, int)>>();
        readonly List<Vector2> centres = new List<Vector2>();

        public NavigationMesh(float minX, float minY, float maxX, float maxY, IEnumerable<IReadOnlyList<Vector2>> obstacles, float radius, bool delaunay = true, bool merge = true)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Radius = radius;
            Boundary = new List<Vector2>
            {
                new Vector2(minX + radius, minY + radius), new Vector2(maxX - radius, minY + radius),
                new Vector2(maxX - radius, maxY - radius), new Vector2(minX + radius, maxY - radius),
            };
            var holes = new List<IReadOnlyList<Vector2>>();
            foreach (IReadOnlyList<Vector2> obstacle in obstacles)
            {
                List<Vector2> grown = Geometry.Inflate(obstacle, radius);
                Inflated.Add(grown);
                holes.Add(grown);
            }
            (Vertices, Triangles) = Triangulator.Triangulate(Boundary, holes);
            if (delaunay) Flips = Triangulator.MakeDelaunay(Vertices, Triangles);
            if (merge) Polygons = Triangulator.MergeConvex(Vertices, Triangles);
            else
            {
                Polygons = new List<List<int>>();
                foreach (int[] t in Triangles) Polygons.Add(new List<int>(t));
            }

            var edges = new Dictionary<(int, int), (int polygon, int a, int b)>();
            for (int p = 0; p < Polygons.Count; p++)
            {
                links.Add(new List<(int, int, int)>());
                Vector2 centre = Vector2.Zero;
                foreach (int v in Polygons[p]) centre += Vertices[v];
                centres.Add(centre / Polygons[p].Count);
            }
            for (int p = 0; p < Polygons.Count; p++)
            {
                List<int> poly = Polygons[p];
                for (int i = 0; i < poly.Count; i++)
                {
                    int a = poly[i], b = poly[(i + 1) % poly.Count];
                    var key = (Math.Min(a, b), Math.Max(a, b));
                    if (edges.TryGetValue(key, out var other))
                    {
                        links[p].Add((other.polygon, a, b));
                        links[other.polygon].Add((p, other.a, other.b));
                    }
                    else edges[key] = (p, a, b);
                }
            }
            BuildMilliseconds = (float)watch.Elapsed.TotalMilliseconds;
        }

        public Vector2 Centre(int polygon) => centres[polygon];

        /// <summary> Where A* takes a path to enter a polygon, to measure the distance it has walked </summary>
        public enum Entry
        {
            /// <summary> Where the straight line from the last entry towards the goal crosses the edge </summary>
            TowardsGoal,
            /// <summary> The middle of the edge </summary>
            Midpoint,
            /// <summary> The point of the edge closest to the last entry </summary>
            Nearest,
        }

        public static readonly Entry[] Entries = { Entry.TowardsGoal, Entry.Midpoint, Entry.Nearest };

        /// <summary> Measure the walked distance pulled tight through the polygons so far (true), or as a polyline of entries </summary>
        public bool TautCost = true;

        /// <summary>
        ///     The length of the shortest path from the start, through the polygons that led to <paramref name="last"/>,
        ///     to <paramref name="point"/> (on the edge out of it, or past it when <paramref name="through"/>)
        /// </summary>
        float TautLength(Vector2 start, int last, Dictionary<int, int> parent, Vector2 point, (int neighbour, int a, int b) exit, bool through)
        {
            var chain = new List<int>();
            for (int p = last; p >= 0; p = parent[p]) chain.Add(p);
            chain.Reverse();
            var portals = new List<Portal> { new Portal { Left = start, Right = start } };
            for (int i = 0; i + 1 < chain.Count; i++)
            {
                foreach (var (neighbour, a, b) in links[chain[i]])
                {
                    if (neighbour != chain[i + 1]) continue;
                    portals.Add(new Portal { Left = Vertices[b], Right = Vertices[a] });
                    break;
                }
            }
            if (through) portals.Add(new Portal { Left = Vertices[exit.b], Right = Vertices[exit.a] });
            portals.Add(new Portal { Left = point, Right = point });
            return Geometry.PathLength(Funnel(portals));
        }

        /// <summary> Where the line from <paramref name="from"/> to <paramref name="goal"/> crosses edge ab, or the end of it nearest to that line </summary>
        static Vector2 Crossing(Vector2 a, Vector2 b, Vector2 from, Vector2 goal)
        {
            Vector2 edge = b - a, line = goal - from;
            float denominator = edge.X * line.Y - edge.Y * line.X;
            float t;
            if (MathF.Abs(denominator) < Geometry.Epsilon) t = 0.5f;
            else
            {
                Vector2 w = from - a;
                t = (w.X * line.Y - w.Y * line.X) / denominator;
            }
            return a + edge * Math.Clamp(t, 0f, 1f);
        }

        public IEnumerable<int> Neighbours(int polygon)
        {
            foreach (var link in links[polygon]) yield return link.neighbour;
        }

        public List<Vector2> PolygonPoints(int polygon)
        {
            var points = new List<Vector2>();
            foreach (int v in Polygons[polygon]) points.Add(Vertices[v]);
            return points;
        }

        /// <summary> The polygon containing <paramref name="point"/>, or -1 if it is outside the mesh </summary>
        public int Locate(Vector2 point)
        {
            for (int p = 0; p < Polygons.Count; p++)
                if (Geometry.InConvex(PolygonPoints(p), point, 1e-4f)) return p;
            return -1;
        }

        public float Area()
        {
            float area = 0f;
            for (int p = 0; p < Polygons.Count; p++) area += Geometry.SignedArea(PolygonPoints(p));
            return area;
        }

        /// <summary>
        ///     A* over the polygons can only guess how far a path walks inside each one, so its choice of which polygons
        ///     to cross is sometimes not the one with the shortest funnel (it may go round the wrong end of a wall). One
        ///     guess alone is out by a few percent on average; searching with three different guesses and keeping the
        ///     shortest pulled path costs three searches of a few hundredths of a millisecond and is wrong far less often
        /// </summary>
        public MeshPath FindPath(Vector2 start, Vector2 goal, IReadOnlyList<Entry> entries = null)
        {
            MeshPath best = null;
            int expanded = 0;
            foreach (Entry entry in entries ?? Entries)
            {
                MeshPath path = FindPath(start, goal, entry);
                expanded += path.Expanded;
                if (best == null || path.Found && (!best.Found || path.Length < best.Length - 1e-4f)) best = path;
            }
            best.Expanded = expanded;
            return best;
        }

        /// <summary>
        ///     A* over the polygons: a step to a neighbour costs the distance from where the search entered the current
        ///     polygon to where it enters the next (see <see cref="Entry"/>). Then the funnel pulls the path tight
        /// </summary>
        public MeshPath FindPath(Vector2 start, Vector2 goal, Entry rule)
        {
            var path = new MeshPath { Rule = rule };
            int from = Locate(start), to = Locate(goal);
            if (from < 0 || to < 0) return path;

            var cost = new Dictionary<int, float> { [from] = 0f };
            var entry = new Dictionary<int, Vector2> { [from] = start };
            var parent = new Dictionary<int, int> { [from] = -1 };
            var closed = new HashSet<int>();
            var open = new MinHeap();
            open.Enqueue(from, Vector2.Distance(start, goal));
            while (open.Count > 0)
            {
                int current = open.Dequeue();
                if (!closed.Add(current)) continue;
                path.Expanded++;
                if (current == to) break;
                foreach (var (neighbour, a, b) in links[current])
                {
                    if (closed.Contains(neighbour)) continue;
                    Vector2 mid = rule switch
                    {
                        Entry.Midpoint => (Vertices[a] + Vertices[b]) * 0.5f,
                        Entry.Nearest => Geometry.ClosestOnSegment(Vertices[a], Vertices[b], entry[current]),
                        _ => Crossing(Vertices[a], Vertices[b], entry[current], goal),
                    };
                    float g = TautCost
                        ? TautLength(start, current, parent, neighbour == to ? goal : mid, neighbour == to ? links[current].Find(l => l.neighbour == to) : default, neighbour == to)
                        : cost[current] + Vector2.Distance(entry[current], mid) + (neighbour == to ? Vector2.Distance(mid, goal) : 0f);
                    if (cost.TryGetValue(neighbour, out float known) && known <= g) continue;
                    cost[neighbour] = g;
                    entry[neighbour] = mid;
                    parent[neighbour] = current;
                    open.Enqueue(neighbour, g + (neighbour == to ? 0f : Vector2.Distance(mid, goal)));
                }
            }
            if (!parent.ContainsKey(to)) return path;

            for (int p = to; p >= 0; p = parent[p]) path.Polygons.Add(p);
            path.Polygons.Reverse();
            path.Found = true;

            // Portals, seen walking forwards: the free space is on the left of each polygon's edges, so leaving a
            // polygon across its edge a→b, a is on the right and b on the left
            path.Portals.Add(new Portal { Left = start, Right = start });
            for (int i = 0; i + 1 < path.Polygons.Count; i++)
            {
                foreach (var (neighbour, a, b) in links[path.Polygons[i]])
                {
                    if (neighbour != path.Polygons[i + 1]) continue;
                    path.Portals.Add(new Portal { Left = Vertices[b], Right = Vertices[a] });
                    break;
                }
            }
            path.Portals.Add(new Portal { Left = goal, Right = goal });

            foreach (Portal portal in path.Portals) path.Midpoints.Add((portal.Left + portal.Right) * 0.5f);
            path.Points.AddRange(Funnel(path.Portals));
            return path;
        }

        /// <summary>
        ///     The "simple stupid funnel algorithm" (Mononen): walk the portals keeping a funnel from the last corner (the
        ///     apex) to the left and right ends seen so far. A new end that narrows the funnel moves that side in; one
        ///     that crosses over the other side means the path must turn at that other side's end, which becomes a corner
        ///     of the path and the new apex
        /// </summary>
        public static List<Vector2> Funnel(IReadOnlyList<Portal> portals)
        {
            var points = new List<Vector2>();
            if (portals.Count == 0) return points;
            Vector2 apex = portals[0].Left, left = portals[0].Left, right = portals[0].Right;
            int apexIndex = 0, leftIndex = 0, rightIndex = 0;
            points.Add(apex);

            for (int i = 1; i < portals.Count; i++)
            {
                Vector2 newLeft = portals[i].Left, newRight = portals[i].Right;

                // Right side: moves in if the new end is to the left of the current right edge
                if (Geometry.Cross(apex, right, newRight) >= 0f)
                {
                    if (apex == right || Geometry.Cross(apex, left, newRight) < 0f)
                    {
                        right = newRight;
                        rightIndex = i;
                    }
                    else
                    {
                        // Crossed the left side: the path turns at the left end
                        apex = left;
                        apexIndex = leftIndex;
                        points.Add(apex);
                        left = right = apex;
                        leftIndex = rightIndex = apexIndex;
                        i = apexIndex;
                        continue;
                    }
                }

                // Left side: moves in if the new end is to the right of the current left edge
                if (Geometry.Cross(apex, left, newLeft) <= 0f)
                {
                    if (apex == left || Geometry.Cross(apex, right, newLeft) > 0f)
                    {
                        left = newLeft;
                        leftIndex = i;
                    }
                    else
                    {
                        apex = right;
                        apexIndex = rightIndex;
                        points.Add(apex);
                        left = right = apex;
                        leftIndex = rightIndex = apexIndex;
                        i = apexIndex;
                        continue;
                    }
                }
            }

            Vector2 end = portals[portals.Count - 1].Left;
            if (points[points.Count - 1] != end) points.Add(end);
            return points;
        }

        /// <summary> A binary heap of (polygon, priority) </summary>
        class MinHeap
        {
            readonly List<(int item, float priority)> heap = new List<(int, float)>();
            public int Count => heap.Count;

            public void Enqueue(int item, float priority)
            {
                heap.Add((item, priority));
                int i = heap.Count - 1;
                while (i > 0)
                {
                    int up = (i - 1) / 2;
                    if (heap[up].priority <= heap[i].priority) break;
                    (heap[up], heap[i]) = (heap[i], heap[up]);
                    i = up;
                }
            }

            public int Dequeue()
            {
                int top = heap[0].item;
                heap[0] = heap[heap.Count - 1];
                heap.RemoveAt(heap.Count - 1);
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, smallest = i;
                    if (l < heap.Count && heap[l].priority < heap[smallest].priority) smallest = l;
                    if (r < heap.Count && heap[r].priority < heap[smallest].priority) smallest = r;
                    if (smallest == i) break;
                    (heap[smallest], heap[i]) = (heap[i], heap[smallest]);
                    i = smallest;
                }
                return top;
            }
        }

        // ---------------------------------------------------------------- the truly shortest path, to compare with

        /// <summary>
        ///     The shortest path of all, for comparison: Dijkstra over the visibility graph of the grown obstacles' corners
        ///     (the shortest path round convex obstacles only ever bends at their corners)
        /// </summary>
        public List<Vector2> ShortestPath(Vector2 start, Vector2 goal)
        {
            var nodes = new List<Vector2> { start, goal };
            foreach (List<Vector2> obstacle in Inflated) nodes.AddRange(obstacle);
            int n = nodes.Count;
            var distance = new float[n];
            var previous = new int[n];
            var done = new bool[n];
            for (int i = 0; i < n; i++)
            {
                distance[i] = float.MaxValue;
                previous[i] = -1;
            }
            distance[0] = 0f;
            for (int iteration = 0; iteration < n; iteration++)
            {
                int u = -1;
                for (int i = 0; i < n; i++)
                    if (!done[i] && (u < 0 || distance[i] < distance[u])) u = i;
                if (u < 0 || distance[u] == float.MaxValue || u == 1) break;
                done[u] = true;
                for (int v = 0; v < n; v++)
                {
                    if (done[v] || !Visible(nodes[u], nodes[v])) continue;
                    float d = distance[u] + Vector2.Distance(nodes[u], nodes[v]);
                    if (d >= distance[v]) continue;
                    distance[v] = d;
                    previous[v] = u;
                }
            }
            var path = new List<Vector2>();
            if (previous[1] < 0 && start != goal) return path;
            for (int i = 1; i >= 0; i = previous[i]) path.Add(nodes[i]);
            path.Reverse();
            return path;
        }

        /// <summary> Can the agent's centre go straight from a to b? </summary>
        public bool Visible(Vector2 a, Vector2 b)
        {
            Vector2 mid = (a + b) * 0.5f;
            foreach (List<Vector2> obstacle in Inflated)
            {
                for (int i = 0; i < obstacle.Count; i++)
                    if (Geometry.ProperlyIntersect(a, b, obstacle[i], obstacle[(i + 1) % obstacle.Count])) return false;
                // A segment between two corners of the same obstacle can cut through it without crossing an edge
                if (Geometry.InConvex(obstacle, mid, -1e-4f)) return false;
            }
            return true;
        }
    }
}

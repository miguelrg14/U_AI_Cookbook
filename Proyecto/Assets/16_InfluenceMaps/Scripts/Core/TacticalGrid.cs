// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.InfluenceMaps
{
    /// <summary>
    ///     The battlefield: a grid of open and blocked cells, with line of sight, distance spreading and paths whose cost
    ///     can depend on each cell. The left half is laid out by hand and the right half mirrors it, so both sides are fair.
    /// </summary>
    public class TacticalGrid
    {
        public const int Width = 64, Height = 36;
        public const float CellSize = 0.5f;
        public static readonly Vector2 Origin = new Vector2(-Width * CellSize * 0.5f, -Height * CellSize * 0.5f);

        /// <summary> Walls of the left half, as inclusive cell rectangles (x0, y0, x1, y1) </summary>
        static readonly (int x0, int y0, int x1, int y1)[] LeftWalls =
        {
            (10, 4, 11, 11), (10, 24, 11, 31),
            (4, 16, 6, 19),
            (16, 2, 22, 3), (16, 32, 22, 33),
            (19, 8, 23, 9), (19, 26, 23, 27),
            (17, 15, 18, 20),
            (26, 11, 27, 14), (26, 21, 27, 24),
        };

        public readonly bool[] Blocked = new bool[Width * Height];

        public TacticalGrid()
        {
            foreach (var (x0, y0, x1, y1) in LeftWalls)
            {
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        Blocked[Index(x, y)] = true;
                        Blocked[Index(Width - 1 - x, y)] = true;
                    }
                }
            }
        }

        public static int Index(int x, int y) => y * Width + x;
        public static bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
        public bool Walkable(int x, int y) => InBounds(x, y) && !Blocked[Index(x, y)];
        public bool Walkable(Vector2 p) => CellOf(p, out int x, out int y) && !Blocked[Index(x, y)];

        public static Vector2 CellCentre(int x, int y) => Origin + new Vector2((x + 0.5f) * CellSize, (y + 0.5f) * CellSize);
        public static Vector2 CellCentre(int index) => CellCentre(index % Width, index / Width);

        public static bool CellOf(Vector2 p, out int x, out int y)
        {
            x = (int)MathF.Floor((p.X - Origin.X) / CellSize);
            y = (int)MathF.Floor((p.Y - Origin.Y) / CellSize);
            return InBounds(x, y);
        }

        public static int IndexOf(Vector2 p)
        {
            CellOf(p, out int x, out int y);
            return Index(Math.Clamp(x, 0, Width - 1), Math.Clamp(y, 0, Height - 1));
        }

        /// <summary> Number of blocked cells (or map edges) among the 8 around the cell: how much cover it has </summary>
        public int Cover(int x, int y)
        {
            int cover = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if ((dx != 0 || dy != 0) && !Walkable(x + dx, y + dy)) cover++;
            return cover;
        }

        // ---------------------------------------------------------------- line of sight

        /// <summary> No wall between a and b (Amanatides and Woo's traversal of the cells the segment crosses) </summary>
        public bool LineOfSight(Vector2 a, Vector2 b)
        {
            Vector2 from = (a - Origin) / CellSize, to = (b - Origin) / CellSize;
            int x = (int)MathF.Floor(from.X), y = (int)MathF.Floor(from.Y);
            int endX = (int)MathF.Floor(to.X), endY = (int)MathF.Floor(to.Y);
            Vector2 d = to - from;
            int stepX = Math.Sign(d.X), stepY = Math.Sign(d.Y);
            float tDeltaX = stepX != 0 ? MathF.Abs(1f / d.X) : float.MaxValue;
            float tDeltaY = stepY != 0 ? MathF.Abs(1f / d.Y) : float.MaxValue;
            float tMaxX = stepX > 0 ? (x + 1 - from.X) * tDeltaX : stepX < 0 ? (from.X - x) * tDeltaX : float.MaxValue;
            float tMaxY = stepY > 0 ? (y + 1 - from.Y) * tDeltaY : stepY < 0 ? (from.Y - y) * tDeltaY : float.MaxValue;
            for (int guard = 0; guard < Width + Height + 4; guard++)
            {
                if (!Walkable(x, y)) return false;
                if (x == endX && y == endY) return true;
                if (tMaxX < tMaxY)
                {
                    tMaxX += tDeltaX;
                    x += stepX;
                }
                else
                {
                    tMaxY += tDeltaY;
                    y += stepY;
                }
            }
            return true;
        }

        // ---------------------------------------------------------------- searches

        static readonly (int dx, int dy, float cost)[] Moves =
        {
            (1, 0, 1f), (-1, 0, 1f), (0, 1, 1f), (0, -1, 1f),
            (1, 1, 1.41421356f), (1, -1, 1.41421356f), (-1, 1, 1.41421356f), (-1, -1, 1.41421356f),
        };

        bool CanMove(int x, int y, int dx, int dy) =>
            Walkable(x + dx, y + dy) && (dx == 0 || dy == 0 || (Walkable(x + dx, y) && Walkable(x, y + dy)));

        readonly float[] distance = new float[Width * Height];
        readonly int[] parent = new int[Width * Height];
        readonly int[] stamp = new int[Width * Height];
        int search;
        readonly MinHeap heap = new MinHeap(Width * Height);

        /// <summary>
        ///     Walking distance (in metres, round walls) from <paramref name="from"/> to every cell closer than
        ///     <paramref name="maxDistance"/>; <paramref name="visit"/> gets each cell index with its distance
        /// </summary>
        public void Spread(Vector2 from, float maxDistance, Action<int, float> visit)
        {
            if (!CellOf(from, out int sx, out int sy) || !Walkable(sx, sy)) return;
            search++;
            heap.Clear();
            int start = Index(sx, sy);
            Reach(start, 0f, -1);
            heap.Push(start, 0f);
            float limit = maxDistance / CellSize;
            while (heap.Count > 0)
            {
                heap.Pop(out int index, out float d);
                if (d > distance[index]) continue;
                visit(index, d * CellSize);
                int x = index % Width, y = index / Width;
                foreach (var (dx, dy, step) in Moves)
                {
                    if (!CanMove(x, y, dx, dy)) continue;
                    int next = Index(x + dx, y + dy);
                    float through = d + step;
                    if (through > limit || (stamp[next] == search && distance[next] <= through)) continue;
                    Reach(next, through, index);
                    heap.Push(next, through);
                }
            }
        }

        void Reach(int index, float d, int from)
        {
            stamp[index] = search;
            distance[index] = d;
            parent[index] = from;
        }

        /// <summary>
        ///     A* from a to b. Each step costs its length times (1 + <paramref name="extraCost"/> of the cell it enters), so
        ///     a cost map can steer the path; with no cost map it is the shortest path. The path is smoothed: cells are
        ///     skipped while a body of the given radius can walk straight and the cost map stays flat along the shortcut.
        /// </summary>
        public List<Vector2> FindPath(Vector2 a, Vector2 b, Func<int, float> extraCost = null, float radius = 0.22f)
        {
            var path = new List<Vector2>();
            if (!CellOf(a, out int sx, out int sy) || !CellOf(b, out int gx, out int gy)) return path;
            if (!Walkable(sx, sy) || !Walkable(gx, gy)) return path;
            int start = Index(sx, sy), goal = Index(gx, gy);
            search++;
            heap.Clear();
            Reach(start, 0f, -1);
            heap.Push(start, Octile(sx, sy, gx, gy));
            bool found = false;
            while (heap.Count > 0)
            {
                heap.Pop(out int index, out float f);
                int x = index % Width, y = index / Width;
                if (f - Octile(x, y, gx, gy) > distance[index] + 1e-4f) continue;
                if (index == goal)
                {
                    found = true;
                    break;
                }
                foreach (var (dx, dy, step) in Moves)
                {
                    if (!CanMove(x, y, dx, dy)) continue;
                    int next = Index(x + dx, y + dy);
                    float through = distance[index] + step * (1f + (extraCost != null ? Math.Max(0f, extraCost(next)) : 0f));
                    if (stamp[next] == search && distance[next] <= through) continue;
                    Reach(next, through, index);
                    heap.Push(next, through + Octile(x + dx, y + dy, gx, gy));
                }
            }
            if (!found) return path;

            var cells = new List<int>();
            for (int i = goal; i != start; i = parent[i]) cells.Add(i);
            cells.Reverse();

            Vector2 anchor = a;
            for (int i = 0; i < cells.Count; i++)
            {
                bool last = i == cells.Count - 1;
                if (last || !Straight(anchor, CellCentre(cells[i + 1]), radius, extraCost))
                {
                    path.Add(last ? b : CellCentre(cells[i]));
                    anchor = CellCentre(cells[i]);
                }
            }
            return path;
        }

        /// <summary> Walking cost of a path: its length, times the cost of each cell it crosses </summary>
        public float PathCost(Vector2 from, List<Vector2> path, Func<int, float> extraCost)
        {
            float cost = 0f;
            foreach (Vector2 point in path)
            {
                float length = Vector2.Distance(from, point);
                int samples = Math.Max(1, (int)(length / 0.1f));
                for (int i = 0; i < samples; i++)
                {
                    Vector2 p = Vector2.Lerp(from, point, (i + 0.5f) / samples);
                    cost += length / samples * (1f + (extraCost != null ? Math.Max(0f, extraCost(IndexOf(p))) : 0f));
                }
                from = point;
            }
            return cost;
        }

        bool Straight(Vector2 a, Vector2 b, float radius, Func<int, float> extraCost)
        {
            Vector2 d = b - a;
            float length = d.Length();
            if (length < 1e-5f) return true;
            Vector2 side = new Vector2(-d.Y, d.X) / length * radius;
            if (!LineOfSight(a + side, b + side) || !LineOfSight(a - side, b - side) || !LineOfSight(a, b)) return false;
            if (extraCost == null) return true;
            // Not across cells that cost more than the ends
            float allowed = Math.Max(Math.Max(0f, extraCost(IndexOf(a))), Math.Max(0f, extraCost(IndexOf(b)))) + 0.05f;
            int samples = Math.Max(1, (int)(length / 0.2f));
            for (int i = 1; i < samples; i++)
                if (Math.Max(0f, extraCost(IndexOf(Vector2.Lerp(a, b, (float)i / samples)))) > allowed) return false;
            return true;
        }

        static float Octile(int x, int y, int gx, int gy)
        {
            int dx = Math.Abs(x - gx), dy = Math.Abs(y - gy);
            return Math.Abs(dx - dy) + 1.41421356f * Math.Min(dx, dy);
        }
    }

    /// <summary> Binary min-heap of cell indices by priority (Unity's .NET profile has no PriorityQueue) </summary>
    public class MinHeap
    {
        readonly int[] items;
        readonly float[] priorities;
        public int Count { get; private set; }

        public MinHeap(int capacity)
        {
            items = new int[capacity * 8 + 8];
            priorities = new float[items.Length];
        }

        public void Clear() => Count = 0;

        public void Push(int item, float priority)
        {
            int i = Count++;
            items[i] = item;
            priorities[i] = priority;
            while (i > 0)
            {
                int up = (i - 1) / 2;
                if (priorities[up] <= priorities[i]) break;
                Swap(i, up);
                i = up;
            }
        }

        public void Pop(out int item, out float priority)
        {
            item = items[0];
            priority = priorities[0];
            Count--;
            items[0] = items[Count];
            priorities[0] = priorities[Count];
            int i = 0;
            while (true)
            {
                int left = i * 2 + 1, right = left + 1, smallest = i;
                if (left < Count && priorities[left] < priorities[smallest]) smallest = left;
                if (right < Count && priorities[right] < priorities[smallest]) smallest = right;
                if (smallest == i) break;
                Swap(i, smallest);
                i = smallest;
            }
        }

        void Swap(int a, int b)
        {
            (items[a], items[b]) = (items[b], items[a]);
            (priorities[a], priorities[b]) = (priorities[b], priorities[a]);
        }
    }
}

// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.Squad
{
    /// <summary> An axis-aligned box: a building (blocks sight and movement) or a low wall (blocks movement only) </summary>
    public struct Box
    {
        public Vector2 Min, Max;
        public bool Tall;

        public Box(float minX, float minY, float maxX, float maxY, bool tall)
        {
            Min = new Vector2(minX, minY);
            Max = new Vector2(maxX, maxY);
            Tall = tall;
        }

        public bool Contains(Vector2 p, float margin = 0f) =>
            p.X >= Min.X - margin && p.X <= Max.X + margin && p.Y >= Min.Y - margin && p.Y <= Max.Y + margin;

        /// <summary> Does the segment a→b pass through the box grown by the margin? (slab test) </summary>
        public bool Crosses(Vector2 a, Vector2 b, float margin = 0f) => Entry(a, b, margin) >= 0f;

        /// <summary> Where along a→b (0 to 1) the segment first enters the grown box, or -1 if it never does </summary>
        public float Entry(Vector2 a, Vector2 b, float margin = 0f)
        {
            Vector2 min = Min - new Vector2(margin), max = Max + new Vector2(margin);
            Vector2 d = b - a;
            float t0 = 0f, t1 = 1f;
            for (int axis = 0; axis < 2; axis++)
            {
                float origin = axis == 0 ? a.X : a.Y, direction = axis == 0 ? d.X : d.Y;
                float lo = axis == 0 ? min.X : min.Y, hi = axis == 0 ? max.X : max.Y;
                if (MathF.Abs(direction) < 1e-7f)
                {
                    if (origin < lo || origin > hi) return -1f;
                    continue;
                }
                float ta = (lo - origin) / direction, tb = (hi - origin) / direction;
                if (ta > tb) (ta, tb) = (tb, ta);
                t0 = MathF.Max(t0, ta);
                t1 = MathF.Min(t1, tb);
                if (t0 > t1) return -1f;
            }
            return t0;
        }
    }

    /// <summary>
    ///     The battlefield: buildings that hide whoever is behind them, and low walls that only protect someone crouched
    ///     right behind them against fire coming over the wall. A grid of cells over it for paths
    /// </summary>
    public class Map
    {
        public const float Width = 40f, Height = 22f, Cell = 0.5f, Clearance = 0.45f;
        /// <summary> A low wall protects a soldier if a shot crosses it this close to the soldier </summary>
        public const float CoverReach = 1.6f;

        public readonly List<Box> Boxes = new List<Box>();
        public readonly int Columns = (int)(Width / Cell), Rows = (int)(Height / Cell);
        bool[] blocked;

        public Map(IEnumerable<Box> boxes)
        {
            Boxes.AddRange(boxes);
            blocked = new bool[Columns * Rows];
            for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Columns; x++)
            {
                Vector2 p = CellCentre(x, y);
                bool b = p.X < Clearance || p.Y < Clearance || p.X > Width - Clearance || p.Y > Height - Clearance;
                foreach (Box box in Boxes) b |= box.Contains(p, Clearance);
                blocked[y * Columns + x] = b;
            }
        }

        /// <summary>
        ///     A village crossroads: the defenders hold a sandbag line on the east, facing west. Two houses and a low
        ///     wall in the middle give the attackers cover on the way in; a row of buildings along the north edge hides a
        ///     way round to the defenders' side
        /// </summary>
        public static Map Village() => new Map(new[]
        {
            new Box(10f, 14f, 16f, 19.5f, true),   // north-west house
            new Box(10f, 2.5f, 15f, 7f, true),     // south-west house
            new Box(20f, 15.5f, 27f, 20f, true),   // north barn
            new Box(21f, 2f, 26f, 6.5f, true),     // south barn
            new Box(28f, 16.5f, 28.6f, 22f, true), // garden wall on the north side
            new Box(12.6f, 9f, 13.2f, 13f, false), // low wall in the gap between the houses
            new Box(18.4f, 8.5f, 19f, 13.5f, false), // low wall in the middle of the field
            new Box(29.6f, 7.5f, 30.2f, 14.5f, false), // the defenders' sandbags
        });

        public static readonly Vector2[] DefenderPosts = { new Vector2(31f, 9f), new Vector2(31f, 11f), new Vector2(31f, 13f) };
        public static readonly Vector2[] AttackerStarts =
        {
            new Vector2(2f, 18f), new Vector2(3.2f, 19f), new Vector2(2f, 20f), new Vector2(3.2f, 17f),
        };

        public Vector2 CellCentre(int x, int y) => new Vector2((x + 0.5f) * Cell, (y + 0.5f) * Cell);
        public (int x, int y) CellOf(Vector2 p) =>
            (Math.Clamp((int)(p.X / Cell), 0, Columns - 1), Math.Clamp((int)(p.Y / Cell), 0, Rows - 1));
        public bool Blocked(int x, int y) => x < 0 || y < 0 || x >= Columns || y >= Rows || blocked[y * Columns + x];
        public bool Blocked(Vector2 p)
        {
            var (x, y) = CellOf(p);
            return Blocked(x, y);
        }

        /// <summary> Can someone at a see someone at b? Only buildings block sight </summary>
        public bool Sees(Vector2 a, Vector2 b)
        {
            foreach (Box box in Boxes)
                if (box.Tall && box.Crosses(a, b)) return false;
            return true;
        }

        /// <summary> Is a soldier at target behind a low wall, seen from shooter? The shot must cross it close to the target </summary>
        public bool Covered(Vector2 shooter, Vector2 target)
        {
            float length = Vector2.Distance(shooter, target);
            if (length < 1e-3f) return false;
            foreach (Box box in Boxes)
            {
                if (box.Tall) continue;
                // Walk the shot backwards from the target: where does it first hit the wall?
                float t = box.Entry(target, shooter);
                if (t >= 0f && t * length <= CoverReach) return true;
            }
            return false;
        }

        /// <summary> Can a soldier walk straight from a to b without touching a box? </summary>
        public bool Walkable(Vector2 a, Vector2 b)
        {
            foreach (Box box in Boxes)
                if (box.Crosses(a, b, Clearance - 0.05f)) return false;
            return a.X >= Clearance - 0.05f && b.X >= Clearance - 0.05f && a.X <= Width - Clearance + 0.05f && b.X <= Width - Clearance + 0.05f &&
                   a.Y >= Clearance - 0.05f && b.Y >= Clearance - 0.05f && a.Y <= Height - Clearance + 0.05f && b.Y <= Height - Clearance + 0.05f;
        }

        /// <summary> The free cell nearest a point </summary>
        public Vector2 NearestFree(Vector2 p)
        {
            var (cx, cy) = CellOf(p);
            if (!Blocked(cx, cy)) return p;
            for (int r = 1; r < 20; r++)
            {
                float best = float.MaxValue;
                Vector2 found = p;
                for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (Blocked(x, y)) continue;
                    float d = Vector2.DistanceSquared(CellCentre(x, y), p);
                    if (d < best)
                    {
                        best = d;
                        found = CellCentre(x, y);
                    }
                }
                if (best < float.MaxValue) return found;
            }
            return p;
        }

        // ---------------------------------------------------------------- paths

        /// <summary>
        ///     A* over the cells, 8 neighbours. Each step costs its length times (1 + danger), where danger is the
        ///     extra cost of being in that cell (how many enemies could shoot at it). Then the path is pulled straight
        ///     where it can be without walking through a box or a more dangerous cell than the ones it skips
        /// </summary>
        public List<Vector2> FindPath(Vector2 from, Vector2 to, float[] danger = null)
        {
            from = NearestFree(from);
            to = NearestFree(to);
            var (sx, sy) = CellOf(from);
            var (gx, gy) = CellOf(to);
            int start = sy * Columns + sx, goal = gy * Columns + gx;
            var cost = new float[Columns * Rows];
            var parent = new int[Columns * Rows];
            for (int i = 0; i < cost.Length; i++)
            {
                cost[i] = float.MaxValue;
                parent[i] = -1;
            }
            var closed = new bool[Columns * Rows];
            var open = new MinHeap();
            cost[start] = 0f;
            open.Push(start, 0f);
            while (open.Count > 0)
            {
                int current = open.Pop();
                if (closed[current]) continue;
                closed[current] = true;
                if (current == goal) break;
                int x = current % Columns, y = current / Columns;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = x + dx, ny = y + dy;
                    if (Blocked(nx, ny)) continue;
                    // No cutting corners past a blocked cell
                    if (dx != 0 && dy != 0 && (Blocked(x + dx, y) || Blocked(x, y + dy))) continue;
                    int next = ny * Columns + nx;
                    if (closed[next]) continue;
                    float step = (dx != 0 && dy != 0 ? 1.41421f : 1f) * Cell;
                    float g = cost[current] + step * (1f + (danger?[next] ?? 0f));
                    if (g >= cost[next]) continue;
                    cost[next] = g;
                    parent[next] = current;
                    open.Push(next, g + Vector2.Distance(CellCentre(nx, ny), to));
                }
            }
            var path = new List<Vector2>();
            if (parent[goal] < 0 && goal != start) return path;
            var cells = new List<int>();
            for (int c = goal; c >= 0; c = parent[c]) cells.Add(c);
            cells.Reverse();

            // Pull it straight
            path.Add(from);
            int anchor = 0;
            while (anchor < cells.Count - 1)
            {
                int far = anchor + 1;
                for (int k = cells.Count - 1; k > anchor + 1; k--)
                {
                    if (Shortcut(cells, anchor, k, danger, anchor == 0 ? from : (Vector2?)null))
                    {
                        far = k;
                        break;
                    }
                }
                anchor = far;
                path.Add(anchor == cells.Count - 1 ? to : CellCentre(cells[anchor] % Columns, cells[anchor] / Columns));
            }
            if (path.Count == 1) path.Add(to);
            return path;
        }

        bool Shortcut(List<int> cells, int i, int k, float[] danger, Vector2? fromOverride)
        {
            Vector2 a = fromOverride ?? CellCentre(cells[i] % Columns, cells[i] / Columns);
            Vector2 b = CellCentre(cells[k] % Columns, cells[k] / Columns);
            if (!Walkable(a, b)) return false;
            if (danger == null) return true;
            float worst = 0f;
            for (int j = i; j <= k; j++) worst = MathF.Max(worst, danger[cells[j]]);
            int samples = (int)(Vector2.Distance(a, b) / (Cell * 0.5f)) + 1;
            for (int s = 0; s <= samples; s++)
            {
                var (x, y) = CellOf(Vector2.Lerp(a, b, s / (float)samples));
                if (danger[y * Columns + x] > worst + 1e-3f) return false;
            }
            return true;
        }

        public static float Length(List<Vector2> path)
        {
            float length = 0f;
            for (int i = 1; i < path.Count; i++) length += Vector2.Distance(path[i - 1], path[i]);
            return length;
        }

        /// <summary> Binary min-heap of cell indices by priority </summary>
        class MinHeap
        {
            readonly List<(int item, float priority)> items = new List<(int, float)>();
            public int Count => items.Count;

            public void Push(int item, float priority)
            {
                items.Add((item, priority));
                int i = items.Count - 1;
                while (i > 0)
                {
                    int up = (i - 1) / 2;
                    if (items[up].priority <= items[i].priority) break;
                    (items[up], items[i]) = (items[i], items[up]);
                    i = up;
                }
            }

            public int Pop()
            {
                int top = items[0].item;
                items[0] = items[items.Count - 1];
                items.RemoveAt(items.Count - 1);
                int i = 0;
                while (true)
                {
                    int l = 2 * i + 1, r = l + 1, smallest = i;
                    if (l < items.Count && items[l].priority < items[smallest].priority) smallest = l;
                    if (r < items.Count && items[r].priority < items[smallest].priority) smallest = r;
                    if (smallest == i) break;
                    (items[smallest], items[i]) = (items[i], items[smallest]);
                    i = smallest;
                }
                return top;
            }
        }
    }
}

// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;

namespace AICookbook.FlowFields
{
    /// <summary> Rectangle of cells, both corners included </summary>
    public readonly struct CellRect
    {
        public readonly int X0, Y0, X1, Y1;

        public CellRect(int x0, int y0, int x1, int y1)
        {
            X0 = Math.Min(x0, x1);
            Y0 = Math.Min(y0, y1);
            X1 = Math.Max(x0, x1);
            Y1 = Math.Max(y0, y1);
        }

        public bool Contains(int x, int y) => x >= X0 && x <= X1 && y >= Y0 && y <= Y1;
    }

    /// <summary>
    ///     The map every group shares: a grid of cells, each with the cost of crossing it (1 open ground, more for mud,
    ///     <see cref="Wall"/> for walls), placed in the world at <see cref="Origin"/> with square cells of <see cref="CellSize"/>.
    /// </summary>
    public class CostGrid
    {
        public const byte Open = 1, Mud = 5, Wall = 255;

        public readonly int Width, Height;
        public readonly float CellSize;
        public readonly Vector2 Origin;
        public readonly byte[] Cost;
        /// <summary> Goes up by one every time a cell changes, so the fields know when to rebuild </summary>
        public int Version { get; private set; }

        public CostGrid(int width, int height, float cellSize, Vector2 origin)
        {
            Width = width;
            Height = height;
            CellSize = cellSize;
            Origin = origin;
            Cost = new byte[width * height];
            Array.Fill(Cost, Open);
        }

        public int Index(int x, int y) => y * Width + x;
        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
        public bool Walkable(int x, int y) => InBounds(x, y) && Cost[Index(x, y)] != Wall;

        public void Set(int x, int y, byte cost)
        {
            if (!InBounds(x, y) || Cost[Index(x, y)] == cost) return;
            Cost[Index(x, y)] = cost;
            Version++;
        }

        /// <summary> Open ground everywhere </summary>
        public void Clear()
        {
            Array.Fill(Cost, Open);
            Version++;
        }

        public void Fill(CellRect rect, byte cost)
        {
            for (int y = rect.Y0; y <= rect.Y1; y++)
                for (int x = rect.X0; x <= rect.X1; x++)
                    Set(x, y, cost);
        }

        public Vector2 CellCentre(int x, int y) => Origin + new Vector2((x + 0.5f) * CellSize, (y + 0.5f) * CellSize);

        public bool CellOf(Vector2 p, out int x, out int y)
        {
            x = (int)Math.Floor((p.X - Origin.X) / CellSize);
            y = (int)Math.Floor((p.Y - Origin.Y) / CellSize);
            return InBounds(x, y);
        }

        /// <summary> Eight moves; a diagonal one may not cut the corner of a wall </summary>
        public static readonly (int dx, int dy, float length)[] Moves =
        {
            (1, 0, 1f), (-1, 0, 1f), (0, 1, 1f), (0, -1, 1f),
            (1, 1, 1.41421356f), (1, -1, 1.41421356f), (-1, 1, 1.41421356f), (-1, -1, 1.41421356f),
        };

        public bool CanMove(int x, int y, int dx, int dy)
        {
            if (!Walkable(x + dx, y + dy)) return false;
            return dx == 0 || dy == 0 || (Walkable(x + dx, y) && Walkable(x, y + dy));
        }

        /// <summary> Cost of stepping from a cell to its neighbour: the length of the step times the cost of the cell entered </summary>
        public float StepCost(int toX, int toY, float length) => length * Cost[Index(toX, toY)];
    }

    /// <summary>
    ///     Flow field towards one goal: a single Dijkstra search spreads outwards from the goal over the whole map
    ///     (the integration field: cost to reach the goal from every cell), and every cell then points to its cheapest
    ///     neighbour. Any number of agents can read their direction from it, wherever they stand, for the cost of one
    ///     search; A* would need one search per agent. It pays off when many agents share the goal.
    /// </summary>
    public class FlowField
    {
        public readonly CostGrid Grid;
        /// <summary> Cost to reach the goal from each cell (infinity: no way there) </summary>
        public readonly float[] Integration;
        /// <summary> Unit direction to the cheapest neighbour of each cell (zero in the goal and where there is no way) </summary>
        public readonly Vector2[] Direction;
        public CellRect Goal { get; private set; }
        public int BuiltVersion { get; private set; } = -1;
        /// <summary> Cells taken out of the queue by the last build, and what it took </summary>
        public int Expanded { get; private set; }
        public double Milliseconds { get; private set; }

        public FlowField(CostGrid grid, CellRect goal)
        {
            Grid = grid;
            Goal = goal;
            Integration = new float[grid.Width * grid.Height];
            Direction = new Vector2[grid.Width * grid.Height];
        }

        public bool Dirty => BuiltVersion != Grid.Version;

        public void SetGoal(CellRect goal)
        {
            Goal = goal;
            BuiltVersion = -1;
        }

        public void Build()
        {
            var timer = Stopwatch.StartNew();
            CostGrid g = Grid;
            Array.Fill(Integration, float.PositiveInfinity);
            var open = new MinHeap();
            for (int y = Goal.Y0; y <= Goal.Y1; y++)
            {
                for (int x = Goal.X0; x <= Goal.X1; x++)
                {
                    if (!g.Walkable(x, y)) continue;
                    Integration[g.Index(x, y)] = 0f;
                    open.Enqueue(g.Index(x, y), 0f);
                }
            }

            // Dijkstra outwards from the goal. Costs are symmetric here, so the cost from the goal to a cell is the
            // cost from the cell to the goal as long as the cost of the cell left is counted, not the one entered
            int expanded = 0;
            while (open.TryDequeue(out int index, out float cost))
            {
                if (cost > Integration[index]) continue; // stale entry
                expanded++;
                int x = index % g.Width, y = index / g.Width;
                float leave = g.Cost[index];
                foreach (var (dx, dy, length) in CostGrid.Moves)
                {
                    if (!g.CanMove(x, y, dx, dy)) continue;
                    int next = g.Index(x + dx, y + dy);
                    float through = cost + length * (leave + g.Cost[next]) * 0.5f;
                    if (through >= Integration[next]) continue;
                    Integration[next] = through;
                    open.Enqueue(next, through);
                }
            }

            // Each cell points to the neighbour with the lowest integration
            for (int y = 0; y < g.Height; y++)
            {
                for (int x = 0; x < g.Width; x++)
                {
                    int index = g.Index(x, y);
                    Direction[index] = Vector2.Zero;
                    float best = Integration[index];
                    if (float.IsInfinity(best) || best == 0f) continue;
                    foreach (var (dx, dy, _) in CostGrid.Moves)
                    {
                        if (!g.CanMove(x, y, dx, dy)) continue;
                        float value = Integration[g.Index(x + dx, y + dy)];
                        if (value >= best) continue;
                        best = value;
                        Direction[index] = Vector2.Normalize(new Vector2(dx, dy));
                    }
                }
            }

            Expanded = expanded;
            BuiltVersion = g.Version;
            Milliseconds = timer.Elapsed.TotalMilliseconds;
        }

        public float IntegrationAt(int x, int y) => Grid.InBounds(x, y) ? Integration[Grid.Index(x, y)] : float.PositiveInfinity;

        /// <summary>
        ///     Direction to follow at any point: the directions of the four nearest cell centres blended by distance
        ///     (cells with no way out are left out), so agents turn smoothly instead of in 45° steps
        /// </summary>
        public Vector2 Sample(Vector2 p)
        {
            CostGrid g = Grid;
            float fx = (p.X - g.Origin.X) / g.CellSize - 0.5f, fy = (p.Y - g.Origin.Y) / g.CellSize - 0.5f;
            int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
            float tx = fx - x0, ty = fy - y0;
            Vector2 sum = Vector2.Zero;
            for (int j = 0; j <= 1; j++)
            {
                for (int i = 0; i <= 1; i++)
                {
                    int x = x0 + i, y = y0 + j;
                    if (!g.Walkable(x, y)) continue;
                    Vector2 d = Direction[g.Index(x, y)];
                    float weight = (i == 0 ? 1f - tx : tx) * (j == 0 ? 1f - ty : ty);
                    sum += d * weight;
                }
            }
            if (sum.LengthSquared() > 1e-6f) return Vector2.Normalize(sum);
            return g.CellOf(p, out int cx, out int cy) && g.Walkable(cx, cy) ? Direction[g.Index(cx, cy)] : Vector2.Zero;
        }

        /// <summary>
        ///     A* from one cell to the same goal, to compare: returns the cost of the path found (infinity if none) and
        ///     how many cells it expanded. The heuristic is the octile distance to the goal rectangle at the lowest cell cost.
        /// </summary>
        public float AStar(int startX, int startY, out int expanded)
        {
            CostGrid g = Grid;
            expanded = 0;
            if (!g.Walkable(startX, startY)) return float.PositiveInfinity;
            var cost = new Dictionary<int, float>();
            var open = new MinHeap();
            int start = g.Index(startX, startY);
            cost[start] = 0f;
            open.Enqueue(start, Heuristic(startX, startY));
            var closed = new HashSet<int>();
            while (open.TryDequeue(out int index, out _))
            {
                if (!closed.Add(index)) continue;
                expanded++;
                int x = index % g.Width, y = index / g.Width;
                if (Goal.Contains(x, y)) return cost[index];
                float here = cost[index], leave = g.Cost[index];
                foreach (var (dx, dy, length) in CostGrid.Moves)
                {
                    if (!g.CanMove(x, y, dx, dy)) continue;
                    int next = g.Index(x + dx, y + dy);
                    float through = here + length * (leave + g.Cost[next]) * 0.5f;
                    if (cost.TryGetValue(next, out float known) && known <= through) continue;
                    cost[next] = through;
                    open.Enqueue(next, through + Heuristic(x + dx, y + dy));
                }
            }
            return float.PositiveInfinity;
        }

        float Heuristic(int x, int y)
        {
            int dx = x < Goal.X0 ? Goal.X0 - x : x > Goal.X1 ? x - Goal.X1 : 0;
            int dy = y < Goal.Y0 ? Goal.Y0 - y : y > Goal.Y1 ? y - Goal.Y1 : 0;
            int straight = Math.Abs(dx - dy), diagonal = Math.Min(dx, dy);
            return (straight + 1.41421356f * diagonal) * CostGrid.Open;
        }
    }
}

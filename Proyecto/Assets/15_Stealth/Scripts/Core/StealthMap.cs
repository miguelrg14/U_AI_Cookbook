// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.Stealth
{
    public enum Tile : byte
    {
        Floor,
        Wall,
        /// <summary> Can be walked through; hides whoever is inside and blocks the view through it </summary>
        Bush,
        /// <summary> Noisy to walk on </summary>
        Gravel,
    }

    /// <summary>
    ///     The level: a grid of tiles, line of sight through it and paths across it. Row 0 of the layout is the top of
    ///     the map; world positions grow upwards (y) and to the right (x).
    /// </summary>
    public class StealthMap
    {
        public const int Width = 48, Height = 27;
        public const float CellSize = 0.5f;
        public static readonly Vector2 Origin = new Vector2(-Width * CellSize * 0.5f, -Height * CellSize * 0.5f);

        /// <summary> # wall, * bush, : gravel, c coin, S start, E exit </summary>
        public static readonly string[] Layout =
        {
            "################################################",
            "#S.....#..........#..........#................E#",
            "#......#..........#..........#.................#",
            "#......#...***....#....c.....#....#######......#",
            "#......#...***....#..........#....#.....#......#",
            "#..........***...........::::.....#..c..#......#",
            "#......#..........#......::::.....#.....#......#",
            "#......#..........#......::::.....###.###......#",
            "####.###..........####.####....................#",
            "#..................................****........#",
            "#..................................****........#",
            "#.....::::.............#####.......****...######",
            "#.....::::.............#...#...................#",
            "#.....::::....***......#.c.#...................#",
            "#.............***......#...#.......#####.......#",
            "#.............***......##.##.......#...#.......#",
            "#..................................#...#....***#",
            "####.#####..............::::.......#...#....***#",
            "#........#..............::::.......##.##....***#",
            "#........#....#######...::::...................#",
            "#........#....#.....#..........................#",
            "#...c....#....#.....#.......***.......::::.....#",
            "#........#....##.####.......***.......::::.....#",
            "#.......................................::::...#",
            "#........#.....................................#",
            "#........#....................................c#",
            "################################################"
        };

        public readonly Tile[] Tiles = new Tile[Width * Height];
        public readonly List<Vector2> Coins = new List<Vector2>();
        public Vector2 Start, Exit;

        public StealthMap()
        {
            for (int row = 0; row < Height; row++)
            {
                for (int x = 0; x < Width; x++)
                {
                    char c = Layout[row][x];
                    int y = Height - 1 - row;
                    Tiles[Index(x, y)] = c switch { '#' => Tile.Wall, '*' => Tile.Bush, ':' => Tile.Gravel, _ => Tile.Floor };
                    if (c == 'c') Coins.Add(CellCentre(x, y));
                    else if (c == 'S') Start = CellCentre(x, y);
                    else if (c == 'E') Exit = CellCentre(x, y);
                }
            }
        }

        public int Index(int x, int y) => y * Width + x;
        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
        public Tile At(int x, int y) => InBounds(x, y) ? Tiles[Index(x, y)] : Tile.Wall;
        public Tile At(Vector2 p) => CellOf(p, out int x, out int y) ? Tiles[Index(x, y)] : Tile.Wall;
        public bool Walkable(int x, int y) => At(x, y) != Tile.Wall;

        public Vector2 CellCentre(int x, int y) => Origin + new Vector2((x + 0.5f) * CellSize, (y + 0.5f) * CellSize);

        public bool CellOf(Vector2 p, out int x, out int y)
        {
            x = (int)MathF.Floor((p.X - Origin.X) / CellSize);
            y = (int)MathF.Floor((p.Y - Origin.Y) / CellSize);
            return InBounds(x, y);
        }

        // ---------------------------------------------------------------- line of sight

        /// <summary>
        ///     Visits the cells the segment from a to b goes through, in order (Amanatides and Woo's grid traversal),
        ///     until <paramref name="visit"/> returns false. Returns false if it was stopped.
        /// </summary>
        public bool Traverse(Vector2 a, Vector2 b, Func<int, int, bool> visit)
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
                if (!visit(x, y)) return false;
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

        /// <summary>
        ///     Can an eye at <paramref name="eye"/> see the point <paramref name="target"/>? Walls block the view, and so
        ///     does looking through a bush; the bush the target stands in, or the eye's own, doesn't count
        /// </summary>
        public bool LineOfSight(Vector2 eye, Vector2 target)
        {
            CellOf(eye, out int ex, out int ey);
            CellOf(target, out int tx, out int ty);
            return Traverse(eye, target, (x, y) =>
            {
                Tile tile = At(x, y);
                if (tile == Tile.Wall) return false;
                if (tile == Tile.Bush && !(x == ex && y == ey) && !(x == tx && y == ty)) return false;
                return true;
            });
        }

        /// <summary> A body of the given radius can walk straight from a to b (three parallel rays find no wall) </summary>
        public bool ClearPath(Vector2 a, Vector2 b, float radius)
        {
            Vector2 d = b - a;
            float length = d.Length();
            if (length < 1e-5f) return Walkable(a);
            Vector2 side = new Vector2(-d.Y, d.X) / length * radius;
            foreach (Vector2 offset in new[] { Vector2.Zero, side, -side })
                if (!Traverse(a + offset, b + offset, (x, y) => Walkable(x, y))) return false;
            return true;
        }

        public bool Walkable(Vector2 p) => CellOf(p, out int x, out int y) && Walkable(x, y);

        // ---------------------------------------------------------------- paths

        static readonly (int dx, int dy, float cost)[] Moves =
        {
            (1, 0, 1f), (-1, 0, 1f), (0, 1, 1f), (0, -1, 1f),
            (1, 1, 1.41421356f), (1, -1, 1.41421356f), (-1, 1, 1.41421356f), (-1, -1, 1.41421356f),
        };

        bool CanMove(int x, int y, int dx, int dy) =>
            Walkable(x + dx, y + dy) && (dx == 0 || dy == 0 || (Walkable(x + dx, y) && Walkable(x, y + dy)));

        /// <summary>
        ///     A* over the cells, then string pulling: points are skipped while the body still fits in a straight line,
        ///     so the path cuts across open floor instead of zigzagging. Empty if there is no way.
        /// </summary>
        public List<Vector2> FindPath(Vector2 from, Vector2 to, float radius = 0.2f, float[] extraCost = null)
        {
            var path = new List<Vector2>();
            if (!CellOf(from, out int sx, out int sy) || !CellOf(to, out int gx, out int gy) || !Walkable(gx, gy)) return path;
            if (!Walkable(sx, sy)) return path;

            int start = Index(sx, sy), goal = Index(gx, gy);
            var cost = new Dictionary<int, float> { [start] = 0f };
            var parent = new Dictionary<int, int>();
            var open = new SortedSet<(float f, int index)>();
            open.Add((Octile(sx, sy, gx, gy), start));
            var closed = new HashSet<int>();
            bool found = false;
            while (open.Count > 0)
            {
                var (_, index) = open.Min;
                open.Remove(open.Min);
                if (!closed.Add(index)) continue;
                if (index == goal)
                {
                    found = true;
                    break;
                }
                int x = index % Width, y = index / Width;
                foreach (var (dx, dy, step) in Moves)
                {
                    if (!CanMove(x, y, dx, dy)) continue;
                    int next = Index(x + dx, y + dy);
                    float through = cost[index] + step * (1f + (extraCost != null ? extraCost[next] : 0f));
                    if (cost.TryGetValue(next, out float known) && known <= through) continue;
                    cost[next] = through;
                    parent[next] = index;
                    open.Add((through + Octile(x + dx, y + dy, gx, gy), next));
                }
            }
            if (!found) return path;

            var cells = new List<Vector2>();
            for (int i = goal; i != start; i = parent[i]) cells.Add(CellCentre(i % Width, i / Width));
            cells.Reverse();
            cells[cells.Count - 1] = to;

            // String pulling (not across costly cells, or the shortcut would undo the detour)
            Vector2 anchor = from;
            for (int i = 0; i < cells.Count; i++)
            {
                bool last = i == cells.Count - 1;
                if (last || !ClearPath(anchor, cells[i + 1], radius) || (extraCost != null && Costly(anchor, cells[i + 1], extraCost)))
                {
                    path.Add(cells[i]);
                    anchor = cells[i];
                }
            }
            return path;
        }

        bool Costly(Vector2 a, Vector2 b, float[] extraCost) => !Traverse(a, b, (x, y) => extraCost[Index(x, y)] <= 0f);

        static float Octile(int x, int y, int gx, int gy)
        {
            int dx = Math.Abs(x - gx), dy = Math.Abs(y - gy);
            return Math.Abs(dx - dy) + 1.41421356f * Math.Min(dx, dy);
        }
    }
}

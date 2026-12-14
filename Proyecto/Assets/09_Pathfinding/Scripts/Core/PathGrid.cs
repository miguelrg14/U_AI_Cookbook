// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace AICookbook.Pathfinding
{
    /// <summary> What the ground of a cell is made of </summary>
    public enum Region : byte
    {
        Road,
        Grass,
        Mud,
        Water,
    }

    /// <summary> What a cell of a flat grid is, for grids drawn by hand: free ground (cost 1), mud or a wall </summary>
    public enum Terrain : byte
    {
        Free,
        Mud,
        Wall,
    }

    /// <summary> Why a cell cannot be walked on </summary>
    public enum Blocked : byte
    {
        None,
        /// <summary> An obstacle is closer to the cell centre than the agent radius </summary>
        Obstacle,
        Water,
        /// <summary> The ground is steeper than <see cref="PathGrid.MaxSlope"/> </summary>
        Steep,
    }

    /// <summary> What a scan of the world found at a cell </summary>
    public struct CellSample
    {
        public Region Region;
        /// <summary> Height of the ground (or of a bridge) at the cell centre </summary>
        public float Height;
        /// <summary> Angle between the ground and the horizontal, in degrees </summary>
        public float Slope;
        public bool Obstacle;
    }

    /// <summary> Cell of the grid: rows go along the world's z axis, columns along x </summary>
    public readonly struct Cell : IEquatable<Cell>
    {
        public readonly int Row;
        public readonly int Column;

        public Cell(int row, int column)
        {
            Row = row;
            Column = column;
        }

        public bool Equals(Cell other) => Row == other.Row && Column == other.Column;
        public override bool Equals(object obj) => obj is Cell other && Equals(other);
        public override int GetHashCode() => Row * 397 ^ Column;
        public static bool operator ==(Cell a, Cell b) => a.Equals(b);
        public static bool operator !=(Cell a, Cell b) => !a.Equals(b);
        public override string ToString() => $"({Row}, {Column})";
    }

    /// <summary>
    ///     Grid graph to search, filled from samples of a world. Each walkable cell is a node connected to its 4 neighbours
    ///     (8 with diagonals). Moving costs 1 straight or √2 diagonally, times the cost of the cell entered.
    ///     <para>
    ///         The cost of a cell starts from its region and slope, and is then blurred with its neighbours (blocked cells count
    ///         as <see cref="BlockedPenalty"/>). The blur makes the cost change gradually, so paths keep away from walls and
    ///         water instead of brushing past them, and stay in the middle of roads instead of on their edge.
    ///     </para>
    /// </summary>
    public class PathGrid
    {
        public static readonly float Diagonal = (float)Math.Sqrt(2.0);

        /// <summary> Cost a blocked cell adds to the blur of its neighbours </summary>
        public const float BlockedPenalty = 10f;

        readonly CellSample[] samples;
        readonly Blocked[] blocked;
        readonly float[] baseCost;
        readonly float[] cost;
        bool dirty;

        public int Rows { get; }
        public int Columns { get; }
        public Cell Start { get; set; }
        public Cell Goal { get; set; }

        /// <summary> Allow diagonal moves (never cutting the corner of a blocked cell) </summary>
        public bool AllowDiagonals { get; set; } = true;

        float maxSlope = 30f, slopeCost = 0.05f;
        int blurRadius;

        /// <summary> Steepest slope that can be walked, in degrees </summary>
        public float MaxSlope { get => maxSlope; set { maxSlope = value; dirty = true; } }

        /// <summary> Extra cost per degree of slope </summary>
        public float SlopeCost { get => slopeCost; set { slopeCost = value; dirty = true; } }

        /// <summary> Radius of the box blur applied to the costs: 0 = none, 1 = 3×3, 2 = 5×5... </summary>
        public int BlurRadius { get => blurRadius; set { blurRadius = value; dirty = true; } }

        public PathGrid(int rows, int columns)
        {
            Rows = rows;
            Columns = columns;
            samples = new CellSample[rows * columns];
            blocked = new Blocked[rows * columns];
            baseCost = new float[rows * columns];
            cost = new float[rows * columns];
            for (int i = 0; i < samples.Length; i++) samples[i].Region = Region.Grass;
            Start = new Cell(0, 0);
            Goal = new Cell(rows - 1, columns - 1);
            Rebuild();
        }

        /// <summary> Grid drawn by hand: every cell free ground (cost 1) until walls or mud are put on it </summary>
        public static PathGrid Flat(int rows, int columns) => Flat(rows, columns, new Cell(0, 0), new Cell(rows - 1, columns - 1));

        public static PathGrid Flat(int rows, int columns, Cell start, Cell goal)
        {
            var grid = new PathGrid(rows, columns) { Start = start, Goal = goal };
            for (int i = 0; i < grid.samples.Length; i++) grid.samples[i].Region = Region.Road;
            grid.Rebuild();
            return grid;
        }

        /// <summary> Cost of walking on each region (water cannot be walked on) </summary>
        public static float RegionCost(Region region) => region switch
        {
            Region.Road => 1f,
            Region.Grass => 2f,
            Region.Mud => 6f,
            _ => float.PositiveInfinity,
        };

        /// <summary>
        ///     Grid from text, one line per row (row 0 first): '=' road, '.' grass, '~' mud, 'w' water, '#' obstacle,
        ///     '^' cliff (too steep), 'S' start and 'G' goal on grass
        /// </summary>
        public static PathGrid Parse(params string[] lines)
        {
            var grid = new PathGrid(lines.Length, lines[0].Length);
            for (int row = 0; row < lines.Length; row++)
            {
                for (int column = 0; column < lines[row].Length; column++)
                {
                    char c = lines[row][column];
                    var cell = new Cell(row, column);
                    var sample = new CellSample
                    {
                        Region = c == '=' ? Region.Road : c == '~' ? Region.Mud : c == 'w' ? Region.Water : Region.Grass,
                        Obstacle = c == '#',
                        Slope = c == '^' ? 60f : 0f,
                    };
                    grid.Set(cell, sample);
                    if (c == 'S') grid.Start = cell;
                    if (c == 'G') grid.Goal = cell;
                }
            }
            grid.Rebuild();
            return grid;
        }

        public int CellCount => Rows * Columns;
        public int Index(Cell cell) => cell.Row * Columns + cell.Column;
        public Cell CellAt(int index) => new Cell(index / Columns, index % Columns);
        public bool InBounds(Cell cell) => cell.Row >= 0 && cell.Row < Rows && cell.Column >= 0 && cell.Column < Columns;

        /// <summary>
        ///     Stores what the world has at <paramref name="cell"/>. Costs are worked out again the next time they are read
        ///     (or when <see cref="Rebuild"/> is called), so filling a whole grid costs one rebuild.
        /// </summary>
        public void Set(Cell cell, CellSample sample)
        {
            samples[Index(cell)] = sample;
            dirty = true;
        }

        public CellSample Sample(Cell cell) => samples[Index(cell)];

        /// <summary> A cell of a flat grid drawn by hand: free ground is road (cost 1), mud costs 6 and walls block </summary>
        public Terrain this[Cell cell]
        {
            get
            {
                CellSample s = samples[Index(cell)];
                return s.Obstacle ? Terrain.Wall : s.Region == Region.Mud ? Terrain.Mud : Terrain.Free;
            }
            set => Set(cell, new CellSample { Region = value == Terrain.Mud ? Region.Mud : Region.Road, Obstacle = value == Terrain.Wall });
        }

        public Blocked BlockedBy(Cell cell) { Refresh(); return blocked[Index(cell)]; }
        public bool Walkable(Cell cell) { Refresh(); return InBounds(cell) && blocked[Index(cell)] == Blocked.None; }

        /// <summary> Cost of the cell from its region and slope alone, before the blur </summary>
        public float BaseCost(Cell cell) { Refresh(); return baseCost[Index(cell)]; }

        /// <summary> Cost of entering <paramref name="cell"/> (infinite when it is blocked) </summary>
        public float Cost(Cell cell) { Refresh(); return cost[Index(cell)]; }

        void Refresh()
        {
            if (dirty) Rebuild();
        }

        /// <summary> Works out which cells are blocked and what each one costs, from the samples and the settings </summary>
        public void Rebuild()
        {
            dirty = false;
            for (int i = 0; i < samples.Length; i++)
            {
                CellSample s = samples[i];
                blocked[i] = s.Obstacle ? Blocked.Obstacle
                    : s.Region == Region.Water ? Blocked.Water
                    : s.Slope > MaxSlope ? Blocked.Steep
                    : Blocked.None;
                baseCost[i] = blocked[i] == Blocked.None ? RegionCost(s.Region) + s.Slope * SlopeCost : BlockedPenalty;
            }

            Blur(baseCost, cost, BlurRadius);
            for (int i = 0; i < cost.Length; i++)
                cost[i] = blocked[i] == Blocked.None ? Math.Max(1f, cost[i]) : float.PositiveInfinity;
        }

        /// <summary>
        ///     Box blur done as two passes (rows, then columns) with a running sum, so the cost does not grow with the radius.
        ///     Cells past the edge repeat the edge cell.
        /// </summary>
        void Blur(float[] source, float[] target, int radius)
        {
            if (radius <= 0)
            {
                Array.Copy(source, target, source.Length);
                return;
            }

            var horizontal = new float[source.Length];
            float window = 2 * radius + 1;
            for (int row = 0; row < Rows; row++)
            {
                float sum = 0f;
                for (int k = -radius; k <= radius; k++) sum += source[row * Columns + Clamp(k, Columns)];
                for (int column = 0; column < Columns; column++)
                {
                    horizontal[row * Columns + column] = sum / window;
                    sum += source[row * Columns + Clamp(column + radius + 1, Columns)] - source[row * Columns + Clamp(column - radius, Columns)];
                }
            }
            for (int column = 0; column < Columns; column++)
            {
                float sum = 0f;
                for (int k = -radius; k <= radius; k++) sum += horizontal[Clamp(k, Rows) * Columns + column];
                for (int row = 0; row < Rows; row++)
                {
                    target[row * Columns + column] = sum / window;
                    sum += horizontal[Clamp(row + radius + 1, Rows) * Columns + column] - horizontal[Clamp(row - radius, Rows) * Columns + column];
                }
            }
        }

        static int Clamp(int i, int count) => i < 0 ? 0 : i >= count ? count - 1 : i;

        static readonly (int dRow, int dColumn)[] Straight = { (-1, 0), (0, 1), (1, 0), (0, -1) };
        static readonly (int dRow, int dColumn)[] Diagonals = { (-1, 1), (1, 1), (1, -1), (-1, -1) };

        /// <summary> Walkable neighbours of <paramref name="cell"/> and the cost of moving to each one </summary>
        public void Neighbours(Cell cell, List<(Cell cell, float cost)> results)
        {
            results.Clear();
            foreach (var (dRow, dColumn) in Straight)
            {
                var next = new Cell(cell.Row + dRow, cell.Column + dColumn);
                if (Walkable(next)) results.Add((next, Cost(next)));
            }

            if (!AllowDiagonals) return;
            foreach (var (dRow, dColumn) in Diagonals)
            {
                var next = new Cell(cell.Row + dRow, cell.Column + dColumn);
                // No squeezing between two blocked cells touching at a corner, nor cutting a blocked cell's corner
                if (!Walkable(next) || !Walkable(new Cell(cell.Row + dRow, cell.Column)) || !Walkable(new Cell(cell.Row, cell.Column + dColumn)))
                    continue;
                results.Add((next, Diagonal * Cost(next)));
            }
        }

        /// <summary>
        ///     Walkable cell closest to <paramref name="cell"/> (itself if it is walkable), or null if no cell is.
        ///     Used when a goal is clicked on a wall, or when an obstacle is dropped on an agent.
        /// </summary>
        public Cell? NearestWalkable(Cell cell)
        {
            if (Walkable(cell)) return cell;
            Cell? best = null;
            int bestDistance = int.MaxValue;
            int maxRing = Math.Max(Rows, Columns);
            // Every cell on ring r is at least r away, so once r² beats the best squared distance nothing closer is left
            for (int ring = 1; ring <= maxRing && ring * ring < bestDistance; ring++)
            {
                for (int dRow = -ring; dRow <= ring; dRow++)
                {
                    for (int dColumn = -ring; dColumn <= ring; dColumn++)
                    {
                        if (Math.Abs(dRow) != ring && Math.Abs(dColumn) != ring) continue; // only the border of the ring
                        var next = new Cell(cell.Row + dRow, cell.Column + dColumn);
                        int distance = dRow * dRow + dColumn * dColumn;
                        if (distance < bestDistance && Walkable(next))
                        {
                            best = next;
                            bestDistance = distance;
                        }
                    }
                }
            }
            return best;
        }
    }
}

// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace AICookbook.Pathfinding
{
    /// <summary> What a cell of the grid is made of </summary>
    public enum Terrain : byte
    {
        Free,
        /// <summary> Can be crossed, but each step on it costs <see cref="PathGrid.MudCost"/> </summary>
        Mud,
        Wall,
    }

    /// <summary> Cell of the grid. Row 0 is the top row. </summary>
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
    ///     Grid graph to search: each free or mud cell is a node connected to its 4 neighbours
    ///     (8 with diagonals). Moving costs 1 straight or √2 diagonally, times the terrain cost of the cell entered.
    /// </summary>
    public class PathGrid
    {
        public const float MudCost = 5f;
        public static readonly float Diagonal = (float)Math.Sqrt(2.0);

        readonly Terrain[,] cells;

        public int Rows { get; }
        public int Columns { get; }
        public Cell Start { get; set; }
        public Cell Goal { get; set; }

        /// <summary> Allow diagonal moves (never cutting the corner of a wall) </summary>
        public bool AllowDiagonals { get; set; } = true;

        public PathGrid(int rows, int columns)
        {
            Rows = rows;
            Columns = columns;
            cells = new Terrain[rows, columns];
            Start = new Cell(0, 0);
            Goal = new Cell(rows - 1, columns - 1);
        }

        /// <summary>
        ///     Grid from text, one line per row: '.' free, '#' wall, '~' mud, 'S' start, 'G' goal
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
                    grid[cell] = c == '#' ? Terrain.Wall : c == '~' ? Terrain.Mud : Terrain.Free;
                    if (c == 'S') grid.Start = cell;
                    if (c == 'G') grid.Goal = cell;
                }
            }
            return grid;
        }

        public Terrain this[Cell cell]
        {
            get => cells[cell.Row, cell.Column];
            set => cells[cell.Row, cell.Column] = value;
        }

        public int CellCount => Rows * Columns;
        public int Index(Cell cell) => cell.Row * Columns + cell.Column;
        public Cell CellAt(int index) => new Cell(index / Columns, index % Columns);

        public bool InBounds(Cell cell) => cell.Row >= 0 && cell.Row < Rows && cell.Column >= 0 && cell.Column < Columns;
        public bool Walkable(Cell cell) => InBounds(cell) && this[cell] != Terrain.Wall;

        /// <summary> Cost of entering <paramref name="cell"/> </summary>
        public float TerrainCost(Cell cell) => this[cell] == Terrain.Mud ? MudCost : 1f;

        public void Clear()
        {
            Array.Clear(cells, 0, cells.Length);
        }

        static readonly (int dRow, int dColumn)[] Straight = { (-1, 0), (0, 1), (1, 0), (0, -1) };
        static readonly (int dRow, int dColumn)[] Diagonals = { (-1, 1), (1, 1), (1, -1), (-1, -1) };

        /// <summary> Walkable neighbours of <paramref name="cell"/> and the cost of moving to each one </summary>
        public void Neighbours(Cell cell, List<(Cell cell, float cost)> results)
        {
            results.Clear();
            foreach (var (dRow, dColumn) in Straight)
            {
                var next = new Cell(cell.Row + dRow, cell.Column + dColumn);
                if (Walkable(next)) results.Add((next, TerrainCost(next)));
            }

            if (!AllowDiagonals) return;
            foreach (var (dRow, dColumn) in Diagonals)
            {
                var next = new Cell(cell.Row + dRow, cell.Column + dColumn);
                // No squeezing between two walls touching at a corner, nor cutting a wall's corner
                if (!Walkable(next) || !Walkable(new Cell(cell.Row + dRow, cell.Column)) || !Walkable(new Cell(cell.Row, cell.Column + dColumn)))
                    continue;
                results.Add((next, Diagonal * TerrainCost(next)));
            }
        }

        public PathGrid Clone()
        {
            var copy = new PathGrid(Rows, Columns) { Start = Start, Goal = Goal, AllowDiagonals = AllowDiagonals };
            Array.Copy(cells, copy.cells, cells.Length);
            return copy;
        }
    }
}

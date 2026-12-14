// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace AICookbook.Pathfinding
{
    /// <summary> Preset grids of the demo, each one chosen to show a difference between the algorithms </summary>
    public static class PathMaps
    {
        public const int Rows = 21;
        public const int Columns = 41;

        public readonly struct Map
        {
            public readonly string Name;
            public readonly string Description;
            public readonly Func<PathGrid> Create;

            public Map(string name, string description, Func<PathGrid> create)
            {
                Name = name;
                Description = description;
                Create = create;
            }
        }

        public static readonly Map[] All =
        {
            new Map("Trap", "A wall shaped like a cup between start and goal. Greedy walks into it; A* backs out much sooner than Dijkstra explores.", Trap),
            new Map("Swamp", "Mud costs 5 per cell. Greedy wades through it; A* and Dijkstra go around because it is cheaper.", Swamp),
            new Map("Maze", "A perfect maze: one single path. The heuristic helps little here, so A* explores almost as much as Dijkstra.", () => Maze(7)),
            new Map("Empty", "Nothing in the way. Draw your own walls and mud.", () => new PathGrid(Rows, Columns) { Start = new Cell(10, 4), Goal = new Cell(10, 36) }),
        };

        /// <summary> A cup-shaped wall open towards the start, with the goal behind it </summary>
        public static PathGrid Trap()
        {
            var grid = new PathGrid(Rows, Columns) { Start = new Cell(10, 5), Goal = new Cell(10, 34) };
            for (int row = 4; row <= 16; row++) grid[new Cell(row, 25)] = Terrain.Wall;
            for (int column = 14; column <= 25; column++)
            {
                grid[new Cell(4, column)] = Terrain.Wall;
                grid[new Cell(16, column)] = Terrain.Wall;
            }
            return grid;
        }

        /// <summary> A wide band of mud across the map, with dry land only near the top and bottom edges </summary>
        public static PathGrid Swamp()
        {
            var grid = new PathGrid(Rows, Columns) { Start = new Cell(10, 3), Goal = new Cell(10, 37) };
            for (int row = 3; row < Rows - 3; row++)
                for (int column = 14; column <= 26; column++)
                    grid[new Cell(row, column)] = Terrain.Mud;
            return grid;
        }

        /// <summary> Perfect maze carved with a randomised depth-first search (same seed, same maze) </summary>
        public static PathGrid Maze(int seed)
        {
            var grid = new PathGrid(Rows, Columns) { Start = new Cell(1, 1), Goal = new Cell(Rows - 2, Columns - 2) };
            for (int row = 0; row < Rows; row++)
                for (int column = 0; column < Columns; column++)
                    grid[new Cell(row, column)] = Terrain.Wall;

            var random = new Random(seed);
            var stack = new Stack<Cell>();
            var start = new Cell(1, 1);
            grid[start] = Terrain.Free;
            stack.Push(start);
            var options = new List<(int dRow, int dColumn)>(4);

            while (stack.Count > 0)
            {
                Cell cell = stack.Peek();
                options.Clear();
                foreach (var (dRow, dColumn) in new[] { (-2, 0), (0, 2), (2, 0), (0, -2) })
                {
                    var next = new Cell(cell.Row + dRow, cell.Column + dColumn);
                    if (next.Row > 0 && next.Row < Rows - 1 && next.Column > 0 && next.Column < Columns - 1 && grid[next] == Terrain.Wall)
                        options.Add((dRow, dColumn));
                }
                if (options.Count == 0)
                {
                    stack.Pop();
                    continue;
                }
                var (r, c) = options[random.Next(options.Count)];
                grid[new Cell(cell.Row + r / 2, cell.Column + c / 2)] = Terrain.Free;
                var carved = new Cell(cell.Row + r, cell.Column + c);
                grid[carved] = Terrain.Free;
                stack.Push(carved);
            }
            return grid;
        }
    }
}

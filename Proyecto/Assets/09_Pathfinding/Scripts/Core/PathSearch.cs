// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace AICookbook.Pathfinding
{
    public enum SearchAlgorithm
    {
        /// <summary> Orders by g + h: cost so far plus estimated cost to the goal. Optimal with an admissible heuristic. </summary>
        AStar,
        /// <summary> Orders by g only: expands in rings of equal cost. Always optimal, but explores everywhere. </summary>
        Dijkstra,
        /// <summary> Orders by h only: heads straight for the goal. Fast, but ignores what the path costs. </summary>
        Greedy,
    }

    public enum Heuristic
    {
        /// <summary> |dx| + |dy|: exact for 4 directions, overestimates with diagonals </summary>
        Manhattan,
        /// <summary> Exact distance on an empty grid with 8 directions </summary>
        Octile,
        /// <summary> Straight-line distance: never overestimates, but is less informed than octile </summary>
        Euclidean,
    }

    public enum SearchStatus { Running, Found, NoPath }

    /// <summary>
    ///     Best-first search on a <see cref="PathGrid"/> that can run one expansion at a time, so the demo can show it working.
    ///     A*, Dijkstra and greedy best-first are the same loop; only the priority of the open list changes.
    /// </summary>
    public class PathSearch
    {
        public PathGrid Grid { get; }
        public SearchAlgorithm Algorithm { get; }
        public Heuristic Heuristic { get; }
        public Cell Start { get; }
        public Cell Goal { get; }
        public SearchStatus Status { get; private set; }

        /// <summary> Nodes taken from the open list and expanded </summary>
        public int Expanded { get; private set; }
        public int OpenCount => open.Count;

        readonly float[] g;
        readonly int[] parent;
        readonly bool[] closed;
        readonly bool[] seen;
        readonly MinHeap open = new MinHeap();
        readonly List<(Cell cell, float cost)> neighbours = new List<(Cell, float)>();
        int goalIndex;

        /// <summary> Last node expanded (-1 before the first step) </summary>
        public int Current { get; private set; } = -1;

        /// <summary> Search from the grid's own start to its own goal </summary>
        public PathSearch(PathGrid grid, SearchAlgorithm algorithm, Heuristic heuristic)
            : this(grid, grid.Start, grid.Goal, algorithm, heuristic) { }

        public PathSearch(PathGrid grid, Cell start, Cell goal, SearchAlgorithm algorithm, Heuristic heuristic)
        {
            Grid = grid;
            Algorithm = algorithm;
            Heuristic = heuristic;
            Start = start;
            Goal = goal;

            int count = grid.CellCount;
            g = new float[count];
            parent = new int[count];
            closed = new bool[count];
            seen = new bool[count];
            for (int i = 0; i < count; i++)
            {
                g[i] = float.PositiveInfinity;
                parent[i] = -1;
            }

            goalIndex = grid.Index(goal);
            if (!grid.Walkable(start) || !grid.Walkable(goal))
            {
                Status = SearchStatus.NoPath;
                return;
            }

            int first = grid.Index(start);
            g[first] = 0f;
            seen[first] = true;
            float h = Estimate(start);
            open.Push(first, Priority(0f, h), h);
        }

        public bool IsClosed(Cell cell) => closed[Grid.Index(cell)];
        /// <summary> In the open list: discovered but not expanded yet </summary>
        public bool IsOpen(Cell cell) { int i = Grid.Index(cell); return seen[i] && !closed[i]; }
        /// <summary> Cost of the best path found so far from the start to <paramref name="cell"/> </summary>
        public float CostTo(Cell cell) => g[Grid.Index(cell)];

        float Priority(float cost, float h) => Algorithm switch
        {
            SearchAlgorithm.Dijkstra => cost,
            SearchAlgorithm.Greedy => h,
            _ => cost + h,
        };

        /// <summary>
        ///     Estimated cost from <paramref name="cell"/> to the goal, assuming the cheapest ground (cost 1) all the way.
        ///     Manhattan with diagonals allowed overestimates, so A* is no longer guaranteed to find the cheapest path.
        /// </summary>
        public float Estimate(Cell cell) => Distance(cell, Goal, Heuristic);

        public static float Distance(Cell a, Cell b, Heuristic heuristic)
        {
            float dx = Math.Abs(a.Column - b.Column);
            float dy = Math.Abs(a.Row - b.Row);
            return heuristic switch
            {
                Heuristic.Manhattan => dx + dy,
                Heuristic.Euclidean => (float)Math.Sqrt(dx * dx + dy * dy),
                _ => Math.Max(dx, dy) + (PathGrid.Diagonal - 1f) * Math.Min(dx, dy),
            };
        }

        /// <summary> Expands one node. Returns false when the search has finished. </summary>
        public bool Step()
        {
            if (Status != SearchStatus.Running) return false;

            int current;
            do
            {
                if (open.Count == 0)
                {
                    Status = SearchStatus.NoPath;
                    return false;
                }
                current = open.Pop();
            } while (closed[current]); // stale copy: the node was pushed again with a better cost

            Current = current;
            closed[current] = true;
            Expanded++;

            if (current == goalIndex)
            {
                Status = SearchStatus.Found;
                return false;
            }

            Grid.Neighbours(Grid.CellAt(current), neighbours);
            foreach (var (cell, cost) in neighbours)
            {
                int next = Grid.Index(cell);
                if (closed[next]) continue;
                float newCost = g[current] + cost;
                if (newCost >= g[next]) continue;

                g[next] = newCost;
                parent[next] = current;
                seen[next] = true;
                float h = Estimate(cell);
                open.Push(next, Priority(newCost, h), h);
            }
            return true;
        }

        /// <summary> Runs the search to the end </summary>
        public PathSearch Run()
        {
            while (Step()) { }
            return this;
        }

        /// <summary> Path from the start to the goal (or to the node being expanded, while it runs) </summary>
        public List<Cell> Path()
        {
            var path = new List<Cell>();
            int node = Status == SearchStatus.Found ? goalIndex : Current;
            while (node >= 0)
            {
                path.Add(Grid.CellAt(node));
                node = parent[node];
            }
            path.Reverse();
            return path;
        }

        /// <summary> Cost of the path found, or infinity when there is none (yet) </summary>
        public float PathCost => Status == SearchStatus.Found ? g[goalIndex] : float.PositiveInfinity;
    }
}

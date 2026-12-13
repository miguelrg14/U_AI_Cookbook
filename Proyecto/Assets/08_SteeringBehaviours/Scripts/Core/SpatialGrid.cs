// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.SteeringBehaviours
{
    /// <summary>
    ///     Uniform grid to find neighbours quickly. Each agent is filed in the cell it is in, so a query
    ///     only checks the cells the search circle touches instead of every agent:
    ///     O(n) per step for the whole flock instead of O(n²).
    /// </summary>
    public class SpatialGrid
    {
        readonly float cellSize;
        readonly Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>();
        readonly Stack<List<int>> pool = new Stack<List<int>>();
        readonly List<Vector2> positions = new List<Vector2>();

        public SpatialGrid(float cellSize)
        {
            this.cellSize = Mathf.Max(0.01f, cellSize);
        }

        public float CellSize => cellSize;

        /// <summary> Files every position again (call once per step) </summary>
        public void Rebuild(IReadOnlyList<Vector2> points)
        {
            foreach (var list in cells.Values)
            {
                list.Clear();
                pool.Push(list);
            }
            cells.Clear();
            positions.Clear();

            for (int i = 0; i < points.Count; i++)
            {
                positions.Add(points[i]);
                long key = Key(Cell(points[i].x), Cell(points[i].y));
                if (!cells.TryGetValue(key, out var list))
                {
                    list = pool.Count > 0 ? pool.Pop() : new List<int>();
                    cells.Add(key, list);
                }
                list.Add(i);
            }
        }

        /// <summary>
        ///     Indices of the points within <paramref name="radius"/> of <paramref name="center"/>
        ///     (except <paramref name="exclude"/>), added to <paramref name="results"/> after clearing it
        /// </summary>
        public void Query(Vector2 center, float radius, List<int> results, int exclude = -1)
        {
            results.Clear();
            float sqrRadius = radius * radius;
            int minX = Cell(center.x - radius), maxX = Cell(center.x + radius);
            int minY = Cell(center.y - radius), maxY = Cell(center.y + radius);

            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    if (!cells.TryGetValue(Key(x, y), out var list)) continue;
                    foreach (int index in list)
                    {
                        if (index == exclude) continue;
                        if ((positions[index] - center).sqrMagnitude <= sqrRadius)
                            results.Add(index);
                    }
                }
            }
        }

        int Cell(float coordinate) => Mathf.FloorToInt(coordinate / cellSize);

        static long Key(int x, int y) => ((long)x << 32) | (uint)y;
    }
}

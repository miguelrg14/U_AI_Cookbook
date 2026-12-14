// Miguel Rodríguez Gallego
using System.Collections.Generic;
using NUnit.Framework;

namespace AICookbook.Pathfinding.Tests
{
    public class PathfindingTests
    {
        const float Tolerance = 1e-3f;

        static PathSearch Solve(PathGrid grid, SearchAlgorithm algorithm, Heuristic heuristic = Heuristic.Octile)
            => new PathSearch(grid, algorithm, heuristic).Run();

        // ---------------------------------------------------------------- heap

        [Test]
        public void MinHeap_PopsInPriorityOrder()
        {
            var heap = new MinHeap();
            var random = new System.Random(1);
            var priorities = new List<float>();
            for (int i = 0; i < 200; i++)
            {
                float p = (float)random.NextDouble() * 100f;
                priorities.Add(p);
                heap.Push(i, p);
            }
            priorities.Sort();
            foreach (float expected in priorities)
            {
                heap.Pop(out float priority);
                Assert.AreEqual(expected, priority);
            }
            Assert.AreEqual(0, heap.Count);
        }

        [Test]
        public void MinHeap_TiesKeepInsertionOrder()
        {
            var heap = new MinHeap();
            for (int i = 0; i < 10; i++) heap.Push(i, 5f);
            for (int i = 0; i < 10; i++) Assert.AreEqual(i, heap.Pop());
        }

        // ---------------------------------------------------------------- grid

        [Test]
        public void Diagonals_NeverCutTheCornerOfAWall()
        {
            var grid = PathGrid.Parse(
                "S#",
                ".G");
            var neighbours = new List<(Cell cell, float cost)>();
            grid.Neighbours(grid.Start, neighbours);
            Assert.IsFalse(neighbours.Exists(n => n.cell == grid.Goal), "the diagonal touches the wall's corner");

            var path = Solve(grid, SearchAlgorithm.AStar).Path();
            Assert.AreEqual(3, path.Count, "goes around: start, below, goal");
        }

        // ---------------------------------------------------------------- correctness

        [Test]
        public void Path_GoesFromStartToGoalThroughAdjacentWalkableCells()
        {
            var grid = PathMaps.Trap();
            var search = Solve(grid, SearchAlgorithm.AStar);
            List<Cell> path = search.Path();

            Assert.AreEqual(SearchStatus.Found, search.Status);
            Assert.AreEqual(grid.Start, path[0]);
            Assert.AreEqual(grid.Goal, path[path.Count - 1]);
            float cost = 0f;
            for (int i = 1; i < path.Count; i++)
            {
                Assert.IsTrue(grid.Walkable(path[i]));
                int dRow = System.Math.Abs(path[i].Row - path[i - 1].Row), dColumn = System.Math.Abs(path[i].Column - path[i - 1].Column);
                Assert.IsTrue(dRow <= 1 && dColumn <= 1 && dRow + dColumn > 0, $"step {i} jumps");
                cost += (dRow + dColumn == 2 ? PathGrid.Diagonal : 1f) * grid.TerrainCost(path[i]);
            }
            Assert.AreEqual(search.PathCost, cost, Tolerance, "the reported cost is the cost of the path");
        }

        [Test]
        public void NoPath_WhenTheGoalIsWalledIn()
        {
            var grid = PathGrid.Parse(
                "S....",
                "...#.",
                "..#G#",
                "...#.");
            grid.AllowDiagonals = false;
            foreach (SearchAlgorithm algorithm in System.Enum.GetValues(typeof(SearchAlgorithm)))
            {
                var search = Solve(grid, algorithm);
                Assert.AreEqual(SearchStatus.NoPath, search.Status, algorithm.ToString());
                Assert.IsTrue(float.IsInfinity(search.PathCost));
            }
        }

        [Test]
        public void AStarAndDijkstra_FindTheCheapestPathOnRandomGrids([Values(false, true)] bool diagonals)
        {
            var random = new System.Random(diagonals ? 11 : 12);
            for (int trial = 0; trial < 40; trial++)
            {
                PathGrid grid = RandomGrid(random, diagonals);
                var dijkstra = Solve(grid, SearchAlgorithm.Dijkstra);
                var aStar = Solve(grid, SearchAlgorithm.AStar, diagonals ? Heuristic.Octile : Heuristic.Manhattan);
                var euclidean = Solve(grid, SearchAlgorithm.AStar, Heuristic.Euclidean);

                Assert.AreEqual(dijkstra.Status, aStar.Status, $"trial {trial}");
                if (dijkstra.Status != SearchStatus.Found) continue;
                Assert.AreEqual(dijkstra.PathCost, aStar.PathCost, Tolerance, $"trial {trial}: A* with an admissible heuristic is optimal");
                Assert.AreEqual(dijkstra.PathCost, euclidean.PathCost, Tolerance, $"trial {trial}");
                Assert.LessOrEqual(aStar.Expanded, dijkstra.Expanded, $"trial {trial}: the heuristic only saves work");
            }
        }

        static PathGrid RandomGrid(System.Random random, bool diagonals)
        {
            var grid = new PathGrid(15, 25) { AllowDiagonals = diagonals };
            for (int row = 0; row < grid.Rows; row++)
                for (int column = 0; column < grid.Columns; column++)
                {
                    double r = random.NextDouble();
                    grid[new Cell(row, column)] = r < 0.25 ? Terrain.Wall : r < 0.4 ? Terrain.Mud : Terrain.Free;
                }
            grid.Start = new Cell(random.Next(grid.Rows), random.Next(grid.Columns));
            grid.Goal = new Cell(random.Next(grid.Rows), random.Next(grid.Columns));
            grid[grid.Start] = Terrain.Free;
            grid[grid.Goal] = Terrain.Free;
            return grid;
        }

        // ---------------------------------------------------------------- what each preset map shows

        [Test]
        public void Swamp_GreedyWadesThroughTheMudAndPaysMore()
        {
            var grid = PathMaps.Swamp();
            var aStar = Solve(grid, SearchAlgorithm.AStar);
            var greedy = Solve(grid, SearchAlgorithm.Greedy);
            Assert.AreEqual(SearchStatus.Found, greedy.Status);
            Assert.Greater(greedy.PathCost, aStar.PathCost * 1.5f);
            Assert.IsTrue(greedy.Path().Exists(c => grid[c] == Terrain.Mud));
            Assert.IsFalse(aStar.Path().Exists(c => grid[c] == Terrain.Mud), "A* goes around the mud");
        }

        [Test]
        public void Trap_AStarExpandsFarFewerNodesThanDijkstra()
        {
            var grid = PathMaps.Trap();
            var aStar = Solve(grid, SearchAlgorithm.AStar);
            var dijkstra = Solve(grid, SearchAlgorithm.Dijkstra);
            Assert.AreEqual(dijkstra.PathCost, aStar.PathCost, Tolerance);
            Assert.Less(aStar.Expanded, dijkstra.Expanded / 2);
        }

        [Test]
        public void Maze_HasExactlyOnePathAndAllAlgorithmsFindIt()
        {
            var grid = PathMaps.Maze(7);
            float cost = Solve(grid, SearchAlgorithm.Dijkstra).PathCost;
            Assert.IsFalse(float.IsInfinity(cost));
            foreach (SearchAlgorithm algorithm in System.Enum.GetValues(typeof(SearchAlgorithm)))
                Assert.AreEqual(cost, Solve(grid, algorithm).PathCost, Tolerance, algorithm.ToString());
        }

        [Test]
        public void ManhattanWithDiagonals_CanMakeAStarReturnALongerPath()
        {
            // Manhattan overestimates when diagonals are allowed, so it is not admissible; on some grid of
            // the random set A* must return a path more expensive than the optimal one
            var random = new System.Random(5);
            bool foundWorse = false;
            for (int trial = 0; trial < 200 && !foundWorse; trial++)
            {
                PathGrid grid = RandomGrid(random, diagonals: true);
                var optimal = Solve(grid, SearchAlgorithm.Dijkstra);
                if (optimal.Status != SearchStatus.Found) continue;
                foundWorse = Solve(grid, SearchAlgorithm.AStar, Heuristic.Manhattan).PathCost > optimal.PathCost + Tolerance;
            }
            Assert.IsTrue(foundWorse);
        }
    }
}

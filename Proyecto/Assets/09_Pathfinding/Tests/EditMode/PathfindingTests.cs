// Miguel Rodríguez Gallego
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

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

        // ---------------------------------------------------------------- grid: what is blocked and what it costs

        [Test]
        public void Rebuild_BlocksObstaclesWaterAndSteepGround()
        {
            var grid = PathGrid.Parse(".#w^=~");
            Assert.AreEqual(Blocked.None, grid.BlockedBy(new Cell(0, 0)));
            Assert.AreEqual(Blocked.Obstacle, grid.BlockedBy(new Cell(0, 1)));
            Assert.AreEqual(Blocked.Water, grid.BlockedBy(new Cell(0, 2)));
            Assert.AreEqual(Blocked.Steep, grid.BlockedBy(new Cell(0, 3)));
            Assert.AreEqual(1f, grid.Cost(new Cell(0, 4)), Tolerance, "road");
            Assert.AreEqual(6f, grid.Cost(new Cell(0, 5)), Tolerance, "mud");
            Assert.IsTrue(float.IsInfinity(grid.Cost(new Cell(0, 1))));

            grid.MaxSlope = 70f;
            grid.Rebuild();
            Assert.AreEqual(Blocked.None, grid.BlockedBy(new Cell(0, 3)), "a higher limit makes the cliff walkable");
            Assert.AreEqual(2f + 60f * grid.SlopeCost, grid.Cost(new Cell(0, 3)), Tolerance, "but it still costs its slope");
        }

        [Test]
        public void Blur_RaisesTheCostNextToObstaclesAndKeepsUniformGroundUnchanged()
        {
            var grid = PathGrid.Parse(
                ".........",
                "....#....",
                ".........");
            grid.BlurRadius = 1;
            grid.Rebuild();

            Assert.Greater(grid.Cost(new Cell(1, 3)), grid.Cost(new Cell(1, 0)), "next to the obstacle costs more than far from it");
            Assert.AreEqual(2f, grid.Cost(new Cell(1, 0)), Tolerance, "grass far from anything keeps its cost");
            Assert.IsTrue(float.IsInfinity(grid.Cost(new Cell(1, 4))), "the obstacle stays blocked");
            Assert.AreEqual(2f, grid.BaseCost(new Cell(1, 3)), Tolerance, "the cost before the blur does not change");
        }

        [Test]
        public void Blur_KeepsPathsAwayFromObstacles()
        {
            // A wall along the middle row: without blur the cheapest path hugs it, with blur it keeps a row away
            var lines = new[]
            {
                ".............",
                ".............",
                "S...........G",
                "..#########..",
                ".............",
            };
            var sharp = PathGrid.Parse(lines);
            var blurred = PathGrid.Parse(lines);
            blurred.BlurRadius = 1;
            blurred.Rebuild();

            int Hugging(PathGrid grid)
            {
                int count = 0;
                foreach (Cell cell in Solve(grid, SearchAlgorithm.AStar).Path())
                    if (cell.Row == 2 && cell.Column >= 2 && cell.Column <= 10) count++;
                return count;
            }
            Assert.AreEqual(9, Hugging(sharp));
            Assert.Less(Hugging(blurred), 9);
        }

        [Test]
        public void Diagonals_NeverCutTheCornerOfABlockedCell()
        {
            var grid = PathGrid.Parse(
                "S#",
                ".G");
            var neighbours = new List<(Cell cell, float cost)>();
            grid.Neighbours(grid.Start, neighbours);
            Assert.IsFalse(neighbours.Exists(n => n.cell == grid.Goal), "the diagonal touches the obstacle's corner");
            Assert.AreEqual(3, Solve(grid, SearchAlgorithm.AStar).Path().Count, "goes around: start, below, goal");
        }

        [Test]
        public void NearestWalkable_IsTheCellItselfOrTheClosestFreeOne()
        {
            var grid = PathGrid.Parse(
                "......",
                ".####.",
                ".####.",
                "......");
            Assert.AreEqual(new Cell(0, 0), grid.NearestWalkable(new Cell(0, 0)));
            Assert.AreEqual(new Cell(0, 2), grid.NearestWalkable(new Cell(1, 2)), "straight up is one cell away");
            Assert.AreEqual(new Cell(3, 3), grid.NearestWalkable(new Cell(2, 3)), "straight down is one cell away");

            Assert.IsNull(PathGrid.Parse("##", "##").NearestWalkable(new Cell(0, 0)), "no free cell anywhere");
        }

        // ---------------------------------------------------------------- searches

        [Test]
        public void Path_GoesFromStartToGoalThroughAdjacentWalkableCells()
        {
            var grid = PathGrid.Parse(
                "S.........",
                ".~~~~####.",
                ".~##=....~",
                ".==#.~#..G");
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
                cost += (dRow + dColumn == 2 ? PathGrid.Diagonal : 1f) * grid.Cost(path[i]);
            }
            Assert.AreEqual(search.PathCost, cost, Tolerance, "the reported cost is the cost of the path");
        }

        [Test]
        public void Search_CanStartAndEndAnywhereOnTheSameGrid()
        {
            var grid = PathGrid.Parse(
                "S....",
                ".....",
                "....G");
            var search = new PathSearch(grid, new Cell(2, 0), new Cell(0, 4), SearchAlgorithm.AStar, Heuristic.Octile).Run();
            List<Cell> path = search.Path();
            Assert.AreEqual(new Cell(2, 0), path[0]);
            Assert.AreEqual(new Cell(0, 4), path[path.Count - 1]);
        }

        [Test]
        public void NoPath_WhenTheGoalIsWalledIn()
        {
            var grid = PathGrid.Parse(
                "S....",
                "...#.",
                "..#Gw",
                "...^.");
            grid.AllowDiagonals = false;
            grid.Rebuild();
            foreach (SearchAlgorithm algorithm in System.Enum.GetValues(typeof(SearchAlgorithm)))
            {
                var search = Solve(grid, algorithm);
                Assert.AreEqual(SearchStatus.NoPath, search.Status, algorithm.ToString());
                Assert.IsTrue(float.IsInfinity(search.PathCost));
            }
        }

        [Test]
        public void Roads_AreWorthADetour()
        {
            // Straight across the grass costs 2 per cell; the road around is longer but cheaper
            var grid = PathGrid.Parse(
                "S.......G",
                "=.......=",
                "=========");
            var aStar = Solve(grid, SearchAlgorithm.AStar);
            Assert.IsTrue(aStar.Path().Exists(c => c.Row == 2), "A* takes the road");
            Assert.AreEqual(Solve(grid, SearchAlgorithm.Dijkstra).PathCost, aStar.PathCost, Tolerance);
        }

        [Test]
        public void Greedy_WadesThroughMudThatAStarGoesAround()
        {
            var grid = PathGrid.Parse(
                ".........",
                "S..~~~..G",
                ".........");
            grid.AllowDiagonals = false;
            grid.Rebuild();
            var aStar = Solve(grid, SearchAlgorithm.AStar);
            var greedy = Solve(grid, SearchAlgorithm.Greedy);
            Assert.IsTrue(greedy.Path().Exists(c => grid.Sample(c).Region == Region.Mud));
            Assert.IsFalse(aStar.Path().Exists(c => grid.Sample(c).Region == Region.Mud));
            Assert.Greater(greedy.PathCost, aStar.PathCost);
        }

        [Test]
        public void AStarAndDijkstra_FindTheCheapestPathOnRandomGrids([Values(false, true)] bool diagonals, [Values(0, 2)] int blur)
        {
            var random = new System.Random(diagonals ? 11 : 12);
            for (int trial = 0; trial < 30; trial++)
            {
                PathGrid grid = RandomGrid(random, diagonals, blur);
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

        [Test]
        public void ManhattanWithDiagonals_CanMakeAStarReturnALongerPath()
        {
            // Manhattan overestimates when diagonals are allowed, so it is not admissible; on some grid of
            // the random set A* must return a path more expensive than the optimal one
            var random = new System.Random(5);
            bool foundWorse = false;
            for (int trial = 0; trial < 200 && !foundWorse; trial++)
            {
                PathGrid grid = RandomGrid(random, diagonals: true, blur: 0);
                var optimal = Solve(grid, SearchAlgorithm.Dijkstra);
                if (optimal.Status != SearchStatus.Found) continue;
                foundWorse = Solve(grid, SearchAlgorithm.AStar, Heuristic.Manhattan).PathCost > optimal.PathCost + Tolerance;
            }
            Assert.IsTrue(foundWorse);
        }

        static PathGrid RandomGrid(System.Random random, bool diagonals, int blur)
        {
            var grid = new PathGrid(15, 25) { AllowDiagonals = diagonals, BlurRadius = blur };
            for (int row = 0; row < grid.Rows; row++)
            {
                for (int column = 0; column < grid.Columns; column++)
                {
                    double r = random.NextDouble();
                    grid.Set(new Cell(row, column), new CellSample
                    {
                        Obstacle = r < 0.22,
                        Region = r < 0.35 ? Region.Mud : r < 0.55 ? Region.Road : Region.Grass,
                        Slope = (float)random.NextDouble() * 25f,
                    });
                }
            }
            grid.Start = new Cell(random.Next(grid.Rows), random.Next(grid.Columns));
            grid.Goal = new Cell(random.Next(grid.Rows), random.Next(grid.Columns));
            grid.Set(grid.Start, new CellSample { Region = Region.Grass });
            grid.Set(grid.Goal, new CellSample { Region = Region.Grass });
            grid.Rebuild();
            return grid;
        }

        // ---------------------------------------------------------------- hand-drawn grids of the 2D demo

        [Test]
        public void HandDrawnGrid_FreeCostsOneMudSixAndWallsBlock()
        {
            var grid = PathGrid.Flat(1, 3);
            grid[new Cell(0, 1)] = Terrain.Mud;
            grid[new Cell(0, 2)] = Terrain.Wall;
            Assert.AreEqual(1f, grid.Cost(new Cell(0, 0)), Tolerance);
            Assert.AreEqual(6f, grid.Cost(new Cell(0, 1)), Tolerance, "costs are worked out again after an edit");
            Assert.IsFalse(grid.Walkable(new Cell(0, 2)));
            Assert.AreEqual(Terrain.Mud, grid[new Cell(0, 1)]);

            grid[new Cell(0, 2)] = Terrain.Free;
            Assert.IsTrue(grid.Walkable(new Cell(0, 2)), "erasing a wall frees the cell");
        }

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

        // ---------------------------------------------------------------- from cells to a path to follow

        [Test]
        public void Waypoints_KeepOnlyTheTurns()
        {
            var straight = new List<Cell> { new Cell(0, 0), new Cell(0, 1), new Cell(0, 2), new Cell(0, 3) };
            CollectionAssert.AreEqual(new[] { new Cell(0, 0), new Cell(0, 3) }, PathSimplifier.Waypoints(straight));

            var corner = new List<Cell> { new Cell(0, 0), new Cell(0, 1), new Cell(0, 2), new Cell(1, 3), new Cell(2, 4), new Cell(3, 4) };
            CollectionAssert.AreEqual(new[] { new Cell(0, 0), new Cell(0, 2), new Cell(2, 4), new Cell(3, 4) }, PathSimplifier.Waypoints(corner));

            Assert.AreEqual(0, PathSimplifier.Waypoints(new List<Cell>()).Count);
            Assert.AreEqual(1, PathSimplifier.Waypoints(new List<Cell> { new Cell(4, 4) }).Count);
        }

        [Test]
        public void TurnPath_PutsEachBoundaryTheTurnDistanceBeforeItsWaypoint()
        {
            var path = new TurnPath(new[] { new Vector2(0, 0), new Vector2(10, 0), new Vector2(10, 1), new Vector2(10, 8) }, 2f, 0f);
            Assert.AreEqual(new Vector2(8, 0), path.BoundaryPoints[1]);
            Assert.AreEqual(new Vector2(10, 0), path.BoundaryPoints[2], "a segment shorter than the turn distance turns right at its start");
            Assert.AreEqual(new Vector2(10, 8), path.BoundaryPoints[3], "the last boundary is on the goal");
            Assert.AreEqual(18f, path.Length, Tolerance);
            Assert.IsTrue(path.Crossed(1, new Vector2(8.5f, 3f)));
            Assert.IsFalse(path.Crossed(1, new Vector2(7.5f, -3f)));
        }

        [Test]
        public void Follower_ReachesTheGoalOfAZigzagAndStopsThere([Values(0f, 1.5f, 4f)] float turnDistance)
        {
            var points = new[] { new Vector2(0, 0), new Vector2(12, 0), new Vector2(12, 9), new Vector2(3, 9), new Vector2(3, 20) };
            var follower = new PathFollower { Position = points[0], Forward = Vector2.right, Speed = 5f, TurnSpeed = 240f };
            follower.Follow(new TurnPath(points, turnDistance, 2f));

            float slowest = 1f;
            int steps = 0;
            while (!follower.Finished && steps < 3000)
            {
                follower.Step(0.02f);
                slowest = Mathf.Min(slowest, follower.SpeedFraction);
                steps++;
            }
            Assert.IsTrue(follower.Finished, "it arrives");
            Assert.Less(Vector2.Distance(follower.Position, points[4]), 0.4f, "and stops on the goal");
            Assert.Less(slowest, 0.5f, "slowing down at the end");
        }

        [Test]
        public void Follower_CutsCornersMoreWithALongerTurnDistance()
        {
            var points = new[] { new Vector2(0, 0), new Vector2(10, 0), new Vector2(10, 10) };
            float Cut(float turnDistance)
            {
                var follower = new PathFollower { Position = points[0], Forward = Vector2.right, Speed = 4f, TurnSpeed = 180f };
                follower.Follow(new TurnPath(points, turnDistance, 0f));
                float closest = float.MaxValue;
                for (int i = 0; i < 2000 && !follower.Finished; i++)
                {
                    follower.Step(0.02f);
                    closest = Mathf.Min(closest, Vector2.Distance(follower.Position, points[1]));
                }
                return closest;
            }
            Assert.Greater(Cut(3f), Cut(0.2f) + 0.5f, "the corner is rounded off further from the waypoint");
        }

        // ---------------------------------------------------------------- the valley of the demo

        [Test]
        public void Valley_HasABridgeWhereverARoadCrossesTheRiver()
        {
            Assert.AreEqual(2, PathWorld.Bridges.Length);
            foreach (BridgeSpec bridge in PathWorld.Bridges)
            {
                Assert.Less(bridge.From.x, PathWorld.RiverX(bridge.From.y) - 3.4f, "starts on the west bank");
                Assert.Greater(bridge.To.x, PathWorld.RiverX(bridge.To.y) + 3.4f, "ends on the east bank");
            }
        }

        [Test]
        public void Valley_EverySpawnCanReachTheGoal()
        {
            PathGrid grid = ValleyGrid(0.5f);
            Cell goal = new Cell((int)PathWorld.DefaultGoal.y, (int)PathWorld.DefaultGoal.x);
            Assert.IsTrue(grid.Walkable(goal));
            foreach (Vector2 spawn in PathWorld.Spawns)
            {
                var start = new Cell((int)spawn.y, (int)spawn.x);
                Assert.IsTrue(grid.Walkable(start), $"spawn {spawn}");
                var search = new PathSearch(grid, start, goal, SearchAlgorithm.AStar, Heuristic.Octile).Run();
                Assert.AreEqual(SearchStatus.Found, search.Status, $"spawn {spawn}");
            }
        }

        [Test]
        public void Valley_TheHillCanOnlyBeLeftByItsRamp()
        {
            // With no slope limit the unit on the hill walks straight off its west side; with the limit it has to go down
            // the ramp on the east, which makes the path longer
            PathGrid grid = ValleyGrid(0.5f);
            var top = new Cell((int)PathWorld.HillCentre.y, (int)PathWorld.HillCentre.x);
            var west = new Cell((int)PathWorld.HillCentre.y, 1);
            float limited = new PathSearch(grid, top, west, SearchAlgorithm.AStar, Heuristic.Octile).Run().PathCost;

            grid.MaxSlope = 90f;
            grid.Rebuild();
            float free = new PathSearch(grid, top, west, SearchAlgorithm.AStar, Heuristic.Octile).Run().PathCost;
            Assert.IsFalse(float.IsInfinity(limited));
            Assert.Greater(limited, free * 1.5f);
        }

        /// <summary> The valley sampled straight from <see cref="PathWorld"/>, without building the scene </summary>
        static PathGrid ValleyGrid(float radius)
        {
            var grid = new PathGrid(PathWorld.Rows, PathWorld.Columns);
            for (int row = 0; row < grid.Rows; row++)
            {
                for (int column = 0; column < grid.Columns; column++)
                {
                    var centre = new Vector2(column + 0.5f, row + 0.5f);
                    float h00 = PathWorld.Height(column, row), h10 = PathWorld.Height(column + 1, row);
                    float h01 = PathWorld.Height(column, row + 1), h11 = PathWorld.Height(column + 1, row + 1);
                    float gx = (h10 + h11 - h00 - h01) * 0.5f, gz = (h01 + h11 - h00 - h10) * 0.5f;
                    var sample = new CellSample
                    {
                        Region = PathWorld.RegionAt(centre.x, centre.y),
                        Slope = Mathf.Atan(Mathf.Sqrt(gx * gx + gz * gz)) * Mathf.Rad2Deg,
                    };
                    foreach (BridgeSpec bridge in PathWorld.Bridges)
                    {
                        Vector2 along = bridge.To - bridge.From;
                        float t = Vector2.Dot(centre - bridge.From, along) / along.sqrMagnitude;
                        if (t >= 0f && t <= 1f && Vector2.Distance(centre, bridge.From + along * t) < bridge.Width * 0.5f)
                        {
                            sample.Region = Region.Road;
                            sample.Slope = 0f;
                        }
                    }
                    foreach (ObstacleSpec obstacle in PathWorld.Obstacles)
                    {
                        // Distance from the centre to the obstacle's footprint, turned into its own axes
                        Vector2 local = Quaternion.Euler(0f, 0f, obstacle.Angle) * (centre - obstacle.Position);
                        Vector2 half = obstacle.Kind == ObstacleKind.Tree ? new Vector2(0.45f, 0.45f) : obstacle.Size * 0.5f;
                        Vector2 outside = new Vector2(Mathf.Max(0f, Mathf.Abs(local.x) - half.x), Mathf.Max(0f, Mathf.Abs(local.y) - half.y));
                        if (outside.magnitude < radius) sample.Obstacle = true;
                    }
                    grid.Set(new Cell(row, column), sample);
                }
            }
            grid.BlurRadius = 1;
            grid.Rebuild();
            return grid;
        }
    }
}

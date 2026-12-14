// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using NVector2 = System.Numerics.Vector2;

namespace AICookbook.FlowFields.Tests
{
    public class FlowFieldTests
    {
        static CostGrid Open(int width = 20, int height = 12) => new CostGrid(width, height, 1f, NVector2.Zero);

        static FlowField Built(CostGrid grid, CellRect goal)
        {
            var field = new FlowField(grid, goal);
            field.Build();
            return field;
        }

        static float Octile(int dx, int dy)
        {
            dx = Math.Abs(dx);
            dy = Math.Abs(dy);
            return Math.Abs(dx - dy) + 1.41421356f * Math.Min(dx, dy);
        }

        // ---------------------------------------------------------------- the field

        [Test]
        public void Integration_OnOpenGround_IsTheOctileDistanceToTheGoal()
        {
            CostGrid grid = Open();
            FlowField field = Built(grid, new CellRect(15, 6, 15, 6));
            for (int y = 0; y < grid.Height; y++)
                for (int x = 0; x < grid.Width; x++)
                    Assert.AreEqual(Octile(x - 15, y - 6), field.IntegrationAt(x, y), 1e-3f, $"{x},{y}");
        }

        [Test]
        public void FollowingTheField_ReachesTheGoal_FromEveryReachableCell([Values(1, 2, 3)] int seed)
        {
            CostGrid grid = RandomGrid(seed);
            var goal = new CellRect(17, 5, 19, 7);
            FlowField field = Built(grid, goal);

            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    if (float.IsInfinity(field.IntegrationAt(x, y))) continue;
                    int cx = x, cy = y;
                    for (int step = 0; step < grid.Width * grid.Height && !goal.Contains(cx, cy); step++)
                    {
                        NVector2 d = field.Direction[grid.Index(cx, cy)];
                        int dx = Math.Sign(MathF.Round(d.X)), dy = Math.Sign(MathF.Round(d.Y));
                        Assert.IsTrue(grid.CanMove(cx, cy, dx, dy), $"from {x},{y} the field points into a wall at {cx},{cy}");
                        Assert.Less(field.IntegrationAt(cx + dx, cy + dy), field.IntegrationAt(cx, cy), "always downhill");
                        cx += dx;
                        cy += dy;
                    }
                    Assert.IsTrue(goal.Contains(cx, cy), $"from {x},{y}");
                }
            }
        }

        [Test]
        public void EnclosedCells_HaveNoWayToTheGoal()
        {
            CostGrid grid = Open();
            grid.Fill(new CellRect(2, 2, 6, 6), CostGrid.Wall);
            grid.Fill(new CellRect(3, 3, 5, 5), CostGrid.Open);
            FlowField field = Built(grid, new CellRect(15, 6, 15, 6));
            Assert.IsTrue(float.IsPositiveInfinity(field.IntegrationAt(4, 4)));
            Assert.AreEqual(NVector2.Zero, field.Direction[grid.Index(4, 4)]);
        }

        [Test]
        public void Diagonals_DoNotCutTheCornerOfAWall()
        {
            CostGrid grid = Open();
            grid.Set(5, 6, CostGrid.Wall);
            Assert.IsFalse(grid.CanMove(5, 5, 1, 1), "the wall is beside the diagonal");
            Assert.IsFalse(grid.CanMove(4, 6, 1, 1));
            Assert.IsTrue(grid.CanMove(5, 5, -1, -1));
        }

        [Test]
        public void Mud_IsWalkedAround_WhenTheDetourIsCheaper()
        {
            CostGrid grid = Open(20, 9);
            grid.Fill(new CellRect(9, 2, 10, 6), CostGrid.Mud);
            FlowField field = Built(grid, new CellRect(19, 4, 19, 4));
            Assert.Greater(field.IntegrationAt(0, 4), 19f, "straight through the mud would cost 19 + 2 × 4");

            // From in front of the mud, the field steers off the straight line
            NVector2 d = field.Direction[grid.Index(8, 4)];
            Assert.Greater(Math.Abs(d.Y), 1e-3f);

            // A mud band across the whole map has to be crossed
            grid.Fill(new CellRect(9, 0, 10, 8), CostGrid.Mud);
            field.Build();
            Assert.AreEqual(19f + 2 * (CostGrid.Mud - 1), field.IntegrationAt(0, 4), 1e-3f);
        }

        [Test]
        public void AStar_FindsTheSameCostAsTheField([Values(1, 2, 3, 4)] int seed)
        {
            CostGrid grid = RandomGrid(seed);
            FlowField field = Built(grid, new CellRect(18, 9, 19, 11));
            var random = new Random(seed);
            for (int i = 0; i < 40; i++)
            {
                int x = random.Next(grid.Width), y = random.Next(grid.Height);
                float cost = field.AStar(x, y, out int expanded);
                Assert.AreEqual(field.IntegrationAt(x, y), cost, 1e-3f, $"{x},{y}");
                if (!float.IsInfinity(cost)) Assert.LessOrEqual(expanded, grid.Width * grid.Height);
            }
        }

        [Test]
        public void Sample_IsAUnitDirection_AndBlendsTheCells()
        {
            CostGrid grid = Open();
            FlowField field = Built(grid, new CellRect(19, 0, 19, 11));
            NVector2 d = field.Sample(new NVector2(5.3f, 6.7f));
            Assert.AreEqual(1f, d.Length(), 1e-4f);
            Assert.Greater(d.X, 0.9f, "towards the goal column");
        }

        [Test]
        public void ChangingTheMap_MarksTheFieldForRebuilding()
        {
            CostGrid grid = Open();
            FlowField field = Built(grid, new CellRect(19, 0, 19, 11));
            Assert.IsFalse(field.Dirty);
            grid.Set(10, 5, CostGrid.Wall);
            Assert.IsTrue(field.Dirty);
            field.Build();
            Assert.IsFalse(field.Dirty);
        }

        static CostGrid RandomGrid(int seed)
        {
            CostGrid grid = Open();
            var random = new Random(seed);
            for (int i = 0; i < 60; i++) grid.Set(random.Next(grid.Width), random.Next(grid.Height), random.NextDouble() < 0.7 ? CostGrid.Wall : CostGrid.Mud);
            return grid;
        }

        // ---------------------------------------------------------------- ORCA

        [Test]
        public void Orca_TwoAgentsHeadOn_PassWithoutTouching()
        {
            NVector2 a = new NVector2(-5f, 0f), b = new NVector2(5f, 0.01f);
            NVector2 va = NVector2.Zero, vb = NVector2.Zero;
            const float radius = 0.3f, speed = 1.5f, dt = 0.05f;
            float closest = float.MaxValue;
            var lines = new List<OrcaLine>();
            for (int i = 0; i < 300; i++)
            {
                lines.Clear();
                lines.Add(Orca.Line(a, va, radius, b, vb, radius, 2f, dt));
                NVector2 na = Orca.Solve(lines, speed, new NVector2(speed, 0f));
                lines.Clear();
                lines.Add(Orca.Line(b, vb, radius, a, va, radius, 2f, dt));
                NVector2 nb = Orca.Solve(lines, speed, new NVector2(-speed, 0f));
                va = na;
                vb = nb;
                a += va * dt;
                b += vb * dt;
                closest = Math.Min(closest, NVector2.Distance(a, b));
            }
            Assert.GreaterOrEqual(closest, 2f * radius - 1e-3f, "they never overlap");
            Assert.Greater(a.X, 4f, "and both get past");
            Assert.Less(b.X, -4f);
        }

        [Test]
        public void Orca_KeepsThePreferredVelocity_WhenNothingIsInTheWay()
        {
            var lines = new List<OrcaLine>
            {
                Orca.Line(NVector2.Zero, new NVector2(1f, 0f), 0.2f, new NVector2(0f, 5f), NVector2.Zero, 0.2f, 1.5f, 0.05f),
            };
            NVector2 v = Orca.Solve(lines, 2f, new NVector2(1f, 0f));
            Assert.AreEqual(1f, v.X, 1e-4f);
            Assert.AreEqual(0f, v.Y, 1e-4f);
        }

        // ---------------------------------------------------------------- the crowd

        static Crowd Run(int map, Avoidance avoidance, int agents, float seconds, out double averageOverlaps, out int peakOverlaps, int seed = 1)
        {
            var crowd = new Crowd(map, agents, seed) { Avoidance = avoidance };
            long overlaps = 0;
            int steps = (int)(seconds * 30f);
            peakOverlaps = 0;
            for (int i = 0; i < steps; i++)
            {
                crowd.Step(1f / 30f);
                overlaps += crowd.OverlappingPairs;
                peakOverlaps = Math.Max(peakOverlaps, crowd.OverlappingPairs);
            }
            averageOverlaps = overlaps / (double)steps;
            return crowd;
        }

        [Test]
        public void Orca_LeavesFarFewerAgentsInsideEachOther([Values(0, 1, 2)] int map)
        {
            Run(map, Avoidance.None, 400, 25f, out double none, out _);
            Run(map, Avoidance.Separation, 400, 25f, out double separation, out _);
            Run(map, Avoidance.Orca, 400, 25f, out double orca, out int peak);
            Assert.Less(separation, none);
            Assert.Less(orca, separation);
            Assert.Less(orca, 2.0, "on average, almost no pair sinks into each other");
            Assert.Less(peak, 50, "not even when the crowds meet head-on");
        }

        [Test]
        public void EveryGroupReachesItsGoal_AndNobodyEndsInAWall([Values(0, 1, 2)] int map)
        {
            Crowd crowd = Run(map, Avoidance.Orca, 200, 30f, out _, out _);
            foreach (Group group in crowd.Groups) Assert.Greater(group.Arrived, 20, Crowd.MapNames[map]);
            foreach (Agent agent in crowd.Agents)
            {
                Assert.IsTrue(crowd.Grid.CellOf(agent.Position, out int x, out int y));
                Assert.IsTrue(crowd.Grid.Walkable(x, y), $"agent at {agent.Position}");
            }
        }

        [Test]
        public void OneFieldPerGroup_CostsFarLessThanAStarPerAgent()
        {
            var crowd = new Crowd(0, 400, 1);
            long fieldCells = crowd.Groups.Sum(g => (long)g.Field.Expanded);
            var (_, astarCells) = crowd.AStarForEveryAgent();
            Assert.Less(fieldCells * 5, astarCells, "two Dijkstra searches against 400 A* searches");
        }

        [Test]
        public void MovingTheGoal_TurnsTheField()
        {
            var crowd = new Crowd(1, 10, 1);
            crowd.SetGoal(0, new CellRect(2, 2, 4, 4));
            NVector2 d = crowd.Groups[0].Field.Sample(crowd.Grid.CellCentre(10, 20));
            Assert.Less(d.X, 0f, "towards the new goal on the left");
        }
    }
}

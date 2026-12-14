// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using NVector2 = System.Numerics.Vector2;

namespace AICookbook.InfluenceMaps.Tests
{
    public class InfluenceMapTests
    {
        const float Dt = 1f / 30f;

        static InfluenceMap Spread(TacticalGrid grid, Source[] blue, Source[] red, float momentum = 0f)
        {
            var map = new InfluenceMap(grid) { Momentum = momentum };
            map.Update(new IReadOnlyList<Source>[] { blue, red });
            return map;
        }

        static int Cell(NVector2 p) => TacticalGrid.IndexOf(p);

        // ---------------------------------------------------------------- the field

        [Test]
        public void Field_IsMirrored_AndEveryPointAndBaseCanBeReached()
        {
            var grid = new TacticalGrid();
            for (int y = 0; y < TacticalGrid.Height; y++)
                for (int x = 0; x < TacticalGrid.Width; x++)
                    Assert.AreEqual(grid.Walkable(x, y), grid.Walkable(TacticalGrid.Width - 1 - x, y), $"cell {x},{y}");

            var battle = new Battle();
            foreach (ControlPoint point in battle.Points)
            {
                Assert.IsTrue(grid.Walkable(point.Position), point.Name);
                foreach (NVector2 home in Battle.Bases) Assert.IsNotEmpty(grid.FindPath(home, point.Position), point.Name);
            }
        }

        // ---------------------------------------------------------------- influence

        [Test]
        public void Influence_FadesWithWalkingDistance_AndEndsAtItsReach()
        {
            var grid = new TacticalGrid();
            var source = new NVector2(-8.5f, 4f);
            var map = Spread(grid, new[] { new Source(source, 1f) }, new Source[0]);
            float previous = float.MaxValue;
            for (float d = 0f; d <= 6f; d += 1f)
            {
                float value = map.Side[0][Cell(source + new NVector2(0f, d))];
                Assert.Less(value, previous + 1e-4f, $"at {d} m");
                previous = value;
            }
            Assert.Greater(map.Side[0][Cell(source)], 0.9f);
            Assert.AreEqual(0f, map.Side[0][Cell(source + new NVector2(map.Reach + 0.5f, 0f))]);
            Assert.AreEqual(0f, map.Side[1][Cell(source)], "the other side has none");
        }

        [Test]
        public void Influence_GoesRoundWalls_NotThroughThem()
        {
            // The west pillar (cells 17-18, rows 15-20) stands between the source and the cell behind it
            var grid = new TacticalGrid();
            NVector2 source = TacticalGrid.CellCentre(15, 17), behind = TacticalGrid.CellCentre(20, 17), open = TacticalGrid.CellCentre(15, 22);
            Assert.AreEqual(NVector2.Distance(source, behind), NVector2.Distance(source, open), 1e-4f);
            var map = Spread(grid, new[] { new Source(source, 1f) }, new Source[0]);
            Assert.Less(map.Side[0][Cell(behind)], map.Side[0][Cell(open)] - 0.1f);
            Assert.Greater(map.Side[0][Cell(behind)], 0f, "it still gets there, the long way round");
        }

        [Test]
        public void Influence_Tension_AndVulnerability_OfTwoEqualForces()
        {
            var grid = new TacticalGrid();
            var map = Spread(grid, new[] { new Source(new NVector2(-2.25f, -5.5f), 1f) }, new[] { new Source(new NVector2(2.25f, -5.5f), 1f) });
            int middle = Cell(new NVector2(0.1f, -5.5f)), mirror = Cell(new NVector2(-0.1f, -5.5f));
            Assert.AreEqual(map.Side[0][middle], map.Side[1][mirror], 1e-4f, "mirrored forces, mirrored maps");

            int blue = Cell(new NVector2(-2.25f, -5.5f));
            Assert.Greater(map.Influence(0, blue), 0f);
            Assert.Less(map.Influence(1, blue), 0f);
            Assert.AreEqual(map.Side[0][blue] + map.Side[1][blue], map.Tension(blue), 1e-5f);
            // Vulnerability is twice the weaker side: highest where both are strong, between the forces
            Assert.AreEqual(2f * Math.Min(map.Side[0][middle], map.Side[1][middle]), map.Vulnerability(middle), 1e-5f);
            Assert.Greater(map.Vulnerability(middle), map.Vulnerability(blue));

            TacticalGrid.CellOf(new NVector2(-0.1f, -5.5f), out int fx, out int fy);
            Assert.IsTrue(map.IsFront(fx, fy), "the front runs between them");
            TacticalGrid.CellOf(new NVector2(-2.25f, -5.5f), out int bx, out int by);
            Assert.IsFalse(map.IsFront(bx, by));
        }

        [Test]
        public void Momentum_MovesTheMapPartOfTheWay_ThenItSettles()
        {
            var grid = new TacticalGrid();
            var source = new[] { new Source(new NVector2(0f, -3f), 1f) };
            var map = new InfluenceMap(grid) { Momentum = 0.6f };
            int cell = Cell(new NVector2(0f, -3f));
            map.Update(new IReadOnlyList<Source>[] { source, new Source[0] });
            float target = Spread(grid, source, new Source[0]).Side[0][cell];
            Assert.AreEqual(0.4f * target, map.Side[0][cell], 1e-4f);
            for (int i = 0; i < 30; i++) map.Update(new IReadOnlyList<Source>[] { source, new Source[0] });
            Assert.AreEqual(target, map.Side[0][cell], 1e-3f);

            // The unit leaves: its trace fades instead of vanishing
            map.Update(new IReadOnlyList<Source>[] { new Source[0], new Source[0] });
            Assert.AreEqual(0.6f * target, map.Side[0][cell], 1e-3f);
        }

        // ---------------------------------------------------------------- tactics

        [Test]
        public void SafePaths_GoRoundEnemyGround_WhenThereIsAnotherWay()
        {
            var battle = new Battle(0);
            // A strong enemy group in the centre; a blue unit crosses from south-west to north-east
            var enemy = new[] { new Source(new NVector2(0f, 0f), 3f) };
            battle.Map.Momentum = 0f;
            battle.Map.Update(new IReadOnlyList<Source>[] { new Source[0], enemy });
            NVector2 from = new NVector2(-6f, -3f), to = new NVector2(6f, 3f);
            Func<int, float> risk = i => battle.RiskAversion * Math.Max(0f, battle.Map.Side[1][i] - battle.Map.Side[0][i]);

            var shortest = battle.Grid.FindPath(from, to);
            var safe = battle.Grid.FindPath(from, to, risk);
            float Danger(List<NVector2> path) => battle.Grid.PathCost(from, path, risk) - battle.Grid.PathCost(from, path, null);
            float Length(List<NVector2> path) => battle.Grid.PathCost(from, path, null);
            Assert.Less(Danger(safe), Danger(shortest) * 0.5f, "far less time on enemy ground");
            Assert.Greater(Length(safe), Length(shortest), "for a longer walk");
            Assert.LessOrEqual(battle.Grid.PathCost(from, safe, risk), battle.Grid.PathCost(from, shortest, risk) + 0.5f, "and cheaper all told");
        }

        [Test]
        public void TheTacticalQuery_PicksCoverOnOwnGround_InsideThePoint_AndSpreadsUnitsOut()
        {
            var battle = new Battle(2);
            ControlPoint west = battle.Points[0];
            battle.Map.Momentum = 0f;
            battle.Map.Update(new IReadOnlyList<Source>[] { new[] { new Source(west.Position + new NVector2(-2f, 0f), 2f) }, new[] { new Source(west.Position + new NVector2(5f, 0f), 2f) } });
            Unit first = battle.Units[0], second = battle.Units[1];
            NVector2 a = battle.FiringPosition(first, west);
            Assert.LessOrEqual(NVector2.Distance(a, west.Position), Battle.CaptureRadius, "close enough to hold the point");
            TacticalGrid.CellOf(a, out int x, out int y);
            Assert.Greater(battle.Grid.Cover(x, y), 0, "next to a wall");
            Assert.AreEqual(battle.Queries[first.Id].Max(c => c.Score), battle.Queries[first.Id].First(c => c.Position == a).Score);

            first.Destination = a;
            NVector2 b = battle.FiringPosition(second, west);
            Assert.Greater(NVector2.Distance(a, b), 0.6f, "the second unit doesn't stand on the first");
        }

        [Test]
        public void AWoundedOutnumberedUnit_FallsBackToItsOwnGround()
        {
            var battle = new Battle(1);
            battle.Map.Momentum = 0f;
            Unit blue = battle.Units.First(u => u.Side == 0), red = battle.Units.First(u => u.Side == 1);
            blue.Position = new NVector2(3f, -6.5f);
            red.Position = new NVector2(6f, -2f);
            blue.Health = 0.2f;
            blue.Objective = 3;
            battle.Map.Update(new IReadOnlyList<Source>[] { new[] { new Source(new NVector2(-5f, -6.5f), 2f) }, new[] { new Source(new NVector2(5f, -6.5f), 3f) } });
            NVector2 safe = battle.SafeSpot(blue);
            Assert.Greater(battle.Map.Influence(0, Cell(safe)), battle.Map.Influence(0, Cell(blue.Position)));
            Assert.Less(safe.X, blue.Position.X, "away from the enemy");
        }

        // ---------------------------------------------------------------- the commander

        [Test]
        public void TheCommander_DefendsAThreatenedPoint_WithJustEnoughUnits()
        {
            var battle = new Battle(10);
            ControlPoint west = battle.Points[0];
            west.Owner = 0;
            west.Progress = 1f;
            // Two red units close in on the blue point
            var reds = battle.Units.Where(u => u.Side == 1).ToList();
            reds[0].Position = west.Position + new NVector2(-1.5f, 1f);
            reds[1].Position = west.Position + new NVector2(-1.5f, -1f);
            for (int i = 2; i < reds.Count; i++) reds[i].Position = Battle.Bases[1];
            battle.Map.Momentum = 0f;
            battle.UpdateInfluence();
            Battle.Assessment assessment = battle.Assess(0, west);
            Assert.IsTrue(assessment.Threatened);

            battle.Step(Dt);
            int defenders = battle.Plan[0][0];
            Assert.Greater(defenders, 0, "some go back to defend");
            Assert.LessOrEqual(defenders, (int)Math.Ceiling(1.3f * assessment.Enemy) + 1, "but only as many as it takes");
            Assert.Greater(battle.Plan[0].Sum() - defenders, 0, "the rest keep attacking");
        }

        [Test]
        public void TheCommander_LeavesAStrongholdAlone_WhileThereIsSomewhereWeaker()
        {
            var battle = new Battle(6) { Threat = 100f }; // defence out of the picture
            foreach (int p in new[] { 0, 1, 3 })
            {
                battle.Points[p].Owner = 0;
                battle.Points[p].Progress = 1f;
            }
            battle.Points[2].Owner = 1;
            battle.Points[4].Owner = 1;
            // Every red unit on the centre; the east point is left empty
            foreach (Unit u in battle.Units.Where(u => u.Side == 1)) u.Position = battle.Points[2].Position + new NVector2(0.5f, 0f);
            foreach (Unit u in battle.Units.Where(u => u.Side == 0)) u.Position = Battle.Bases[0];
            battle.Map.Momentum = 0f;
            battle.UpdateInfluence();
            Assert.IsTrue(battle.Assess(0, battle.Points[2]).IsStronghold);
            Assert.IsFalse(battle.Assess(0, battle.Points[4]).IsStronghold);

            battle.Step(Dt);
            Assert.AreEqual(0, battle.Plan[0][2], "nobody walks into the stronghold");
            Assert.AreEqual(6, battle.Plan[0][4], "they go round it to the east point");

            // Without the maps, they go to the nearest point they don't hold: straight into it
            var blind = new Battle(6) { CommanderReadsMaps = false };
            foreach (int p in new[] { 0, 1, 3 }) blind.Points[p].Owner = 0;
            blind.Points[2].Owner = 1;
            blind.Points[4].Owner = 1;
            foreach (Unit u in blind.Units.Where(u => u.Side == 0)) u.Position = Battle.Bases[0];
            blind.Step(Dt);
            Assert.AreEqual(6, blind.Plan[0][2]);
        }

        // ---------------------------------------------------------------- the skirmish

        [Test]
        public void Points_AreTakenOnlyWhenUncontested()
        {
            var battle = new Battle(1);
            Unit blue = battle.Units.First(u => u.Side == 0), red = battle.Units.First(u => u.Side == 1);
            ControlPoint south = battle.Points[3];
            blue.Position = south.Position + new NVector2(-0.5f, 0f);
            red.Position = Battle.Bases[1];
            float before = south.Progress;
            battle.Step(Dt);
            Assert.Greater(south.Progress, before, "blue alone: it moves towards blue");

            south.Progress = 0.5f;
            red.Position = south.Position + new NVector2(0.5f, 0.8f);
            blue.Position = south.Position + new NVector2(-0.5f, 0f);
            battle.Step(Dt);
            Assert.AreEqual(0.5f, south.Progress, 1e-5f, "both there: no change");
        }

        [Test]
        public void TheSkirmish_IsFought_AndPointsChangeHands()
        {
            var battle = new Battle(10, 3);
            int changes = 0;
            var owners = battle.Points.Select(p => p.Owner).ToArray();
            for (int i = 0; i < 30 * 150; i++)
            {
                battle.Step(Dt);
                foreach (Unit u in battle.Units)
                    if (u.Alive) Assert.IsTrue(battle.Grid.Walkable(u.Position), $"unit {u.Id} in a wall");
                for (int p = 0; p < owners.Length; p++)
                {
                    if (battle.Points[p].Owner != owners[p]) changes++;
                    owners[p] = battle.Points[p].Owner;
                }
            }
            Assert.Greater(battle.Score[0], 0f);
            Assert.Greater(battle.Score[1], 0f);
            Assert.Greater(battle.Kills[0] + battle.Kills[1], 20, "they fight");
            Assert.Greater(changes, 15, "points change hands: nobody digs in for good");
        }
    }
}

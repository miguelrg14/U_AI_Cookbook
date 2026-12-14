// Miguel Rodríguez Gallego
using System;
using System.Linq;
using NUnit.Framework;
using NVector2 = System.Numerics.Vector2;

namespace AICookbook.Stealth.Tests
{
    public class StealthTests
    {
        const float Dt = 1f / 30f;

        static NVector2 Cell(StealthMap map, int x, int row) => map.CellCentre(x, StealthMap.Height - 1 - row);

        /// <summary> A world with one guard at a cell, looking along <paramref name="facing"/>; the others are sent far away and blinded </summary>
        static StealthWorld OneGuard(int x, int row, NVector2 facing, out Guard guard)
        {
            var world = new StealthWorld();
            guard = world.Guards[0];
            world.Guards.RemoveRange(1, world.Guards.Count - 1);
            guard.Position = Cell(world.Map, x, row);
            guard.Facing = NVector2.Normalize(facing);
            guard.Route.Clear();
            guard.Route.Add(guard.Position);
            return world;
        }

        // ---------------------------------------------------------------- the level

        [Test]
        public void Level_IsClosed_AndEveryPlaceCanBeReached()
        {
            var map = new StealthMap();
            Assert.AreEqual(StealthMap.Height, StealthMap.Layout.Length);
            Assert.IsTrue(StealthMap.Layout.All(row => row.Length == StealthMap.Width));
            for (int x = 0; x < StealthMap.Width; x++) Assert.AreEqual(Tile.Wall, map.At(x, 0));
            Assert.AreEqual(5, map.Coins.Count);
            foreach (NVector2 coin in map.Coins) Assert.IsNotEmpty(map.FindPath(map.Start, coin), $"coin at {coin}");
            Assert.IsNotEmpty(map.FindPath(map.Start, map.Exit));

            var world = new StealthWorld();
            foreach (Guard guard in world.Guards)
                for (int i = 0; i < guard.Route.Count; i++)
                    Assert.IsNotEmpty(map.FindPath(guard.Route[i], guard.Route[(i + 1) % guard.Route.Count]), $"guard {guard.Id} waypoint {i}");
        }

        [Test]
        public void Paths_KeepClearOfWalls_AndGoRoundCostlyCells()
        {
            var map = new StealthMap();
            var path = map.FindPath(map.Start, map.Exit, 0.2f);
            NVector2 from = map.Start;
            foreach (NVector2 point in path)
            {
                Assert.IsTrue(map.ClearPath(from, point, 0.19f), $"{from} → {point}");
                from = point;
            }

            // Make a band of the open floor costly: a path that can go round it does
            var cost = new float[StealthMap.Width * StealthMap.Height];
            for (int row = 9; row <= 10; row++)
                for (int x = 10; x <= 30; x++)
                    cost[map.Index(x, StealthMap.Height - 1 - row)] = 20f;
            var round = map.FindPath(Cell(map, 12, 13), Cell(map, 20, 3), 0.2f, cost);
            from = Cell(map, 12, 13);
            foreach (NVector2 point in round)
            {
                // Sampled along the way (a diagonal step may graze the corner of a costly cell)
                for (float t = 0.013f; t < 1f; t += 0.05f)
                {
                    map.CellOf(NVector2.Lerp(from, point, t), out int x, out int y);
                    Assert.AreEqual(0f, cost[map.Index(x, y)], "crosses the costly band");
                }
                from = point;
            }
        }

        // ---------------------------------------------------------------- senses

        [Test]
        public void LineOfSight_IsBlockedByWallsAndBushes()
        {
            var map = new StealthMap();
            Assert.IsTrue(map.LineOfSight(Cell(map, 2, 2), Cell(map, 5, 5)), "open room");
            Assert.IsFalse(map.LineOfSight(Cell(map, 5, 2), Cell(map, 10, 2)), "a wall in between");
            Assert.IsFalse(map.LineOfSight(Cell(map, 9, 4), Cell(map, 16, 4)), "through a bush");
            Assert.IsTrue(map.LineOfSight(Cell(map, 9, 4), Cell(map, 11, 4)), "into the bush the target is in");
        }

        [Test]
        public void Guards_SeeInACone_FeelCloseBy_AndMissWhoIsHiddenInABush()
        {
            var world = OneGuard(20, 9, new NVector2(1f, 0f), out Guard guard);
            NVector2 g = guard.Position;
            Assert.IsTrue(world.CanSee(guard, g + new NVector2(4f, -0.4f)), "ahead");
            Assert.IsFalse(world.CanSee(guard, g + new NVector2(-4f, 0f)), "behind");
            Assert.IsFalse(world.CanSee(guard, g + new NVector2(world.SightRange + 1f, 0f)), "too far");
            Assert.IsTrue(world.CanSee(guard, g + new NVector2(-0.8f, 0f)), "right behind it: felt");

            // The edge of the bush of rows 9-11, columns 35-38: hidden from afar, seen from close by
            NVector2 bush = Cell(world.Map, 35, 10);
            guard.Position = bush + new NVector2(-5f, 0f);
            Assert.IsFalse(world.CanSee(guard, bush));
            guard.Position = bush + new NVector2(-1.2f, 0f);
            Assert.IsTrue(world.CanSee(guard, bush));
        }

        static float TimeToChase(float distance)
        {
            var world = OneGuard(12, 9, new NVector2(1f, 0f), out Guard guard);
            for (int i = 0; i < 600; i++)
            {
                world.PlayerPosition = guard.Position + new NVector2(distance, 0f);
                world.Step(Dt, NVector2.Zero, false);
                if (guard.State == GuardState.Chase) return i * Dt;
            }
            return float.MaxValue;
        }

        [Test]
        public void Awareness_FillsFasterUpClose_AndPassesThroughSuspicion()
        {
            float close = TimeToChase(2f), far = TimeToChase(6f);
            Assert.Less(close, far);
            Assert.Less(far, 5f, "but it does fill in the end");

            var world = OneGuard(12, 9, new NVector2(1f, 0f), out Guard guard);
            bool suspicious = false;
            for (int i = 0; i < 300 && guard.State != GuardState.Chase; i++)
            {
                world.PlayerPosition = guard.Position + new NVector2(6.5f, 0f);
                world.Step(Dt, NVector2.Zero, false);
                suspicious |= guard.State == GuardState.Suspicious;
            }
            Assert.IsTrue(suspicious, "suspicious before sure");
        }

        [Test]
        public void Footsteps_AreHeard_WhenRunning_AndWallsMuffleThem()
        {
            // Walking on floor is silent, running is not
            var world = OneGuard(12, 9, new NVector2(-1f, 0f), out Guard guard);
            world.PlayerPosition = Cell(world.Map, 18, 13);
            for (int i = 0; i < 30; i++) world.Step(Dt, new NVector2(1f, 0f), false);
            Assert.AreEqual(GuardState.Patrol, guard.State, "walking: silent");
            for (int i = 0; i < 30; i++) world.Step(Dt, new NVector2(-1f, 0f), true);
            Assert.AreEqual(GuardState.Suspicious, guard.State, "running: heard");
            Assert.Less(NVector2.Distance(guard.PointOfInterest, world.PlayerPosition), 1.5f, "goes to look where the sound came from");

            // The same sound behind a wall only carries half as far
            world = OneGuard(4, 4, new NVector2(-1f, 0f), out guard);
            var noise = new Noise { Position = Cell(world.Map, 10, 4), Radius = 5f };
            Assert.Greater(NVector2.Distance(guard.Position, noise.Position), noise.Radius * 0.5f);
            world.Noises.Add(noise);
            world.Step(Dt, NVector2.Zero, false);
            Assert.AreEqual(GuardState.Patrol, guard.State);
        }

        [Test]
        public void AGuardThatSpotsTheIntruder_CallsTheOthers()
        {
            var world = new StealthWorld();
            Guard spotter = world.Guards[0], other = world.Guards[1];
            spotter.Position = Cell(world.Map, 29, 12);
            spotter.Facing = new NVector2(1f, 0f);
            spotter.Route.Clear();
            spotter.Route.Add(spotter.Position);
            other.Position = Cell(world.Map, 33, 15);
            other.Facing = new NVector2(0f, -1f);
            world.PlayerPosition = spotter.Position + new NVector2(1.5f, 0.4f);
            for (int i = 0; i < 60 && spotter.State != GuardState.Chase; i++) world.Step(Dt, NVector2.Zero, false);
            Assert.AreEqual(GuardState.Chase, spotter.State);
            world.Step(Dt, NVector2.Zero, false);
            Assert.AreEqual(GuardState.Chase, other.State, "heard the call");
            Assert.Less(NVector2.Distance(other.LastSeen, world.PlayerPosition), 0.5f, "and knows where the intruder was");
        }

        // ---------------------------------------------------------------- the occupancy map

        [Test]
        public void Occupancy_Spreads_WithoutLosingProbability_OrEnteringWalls()
        {
            var map = new StealthMap();
            var occupancy = new OccupancyMap(map);
            occupancy.Seed(Cell(map, 4, 8)); // the door of the start room
            for (int i = 0; i < 90; i++) occupancy.Spread(Dt);
            Assert.AreEqual(1f, occupancy.Sum(), 1e-3f);
            int reached = 0;
            for (int i = 0; i < occupancy.Probability.Length; i++)
            {
                if (occupancy.Probability[i] <= 0f) continue;
                reached++;
                Assert.AreNotEqual(Tile.Wall, map.Tiles[i]);
            }
            Assert.Greater(reached, 20, "it has spread out");
        }

        [Test]
        public void Occupancy_ClearedCells_DropToZero_AndTheRestScalesUp()
        {
            var map = new StealthMap();
            var occupancy = new OccupancyMap(map);
            occupancy.Seed(Cell(map, 20, 12));
            for (int i = 0; i < 30; i++) occupancy.Spread(Dt);
            int centre = map.Index(20, StealthMap.Height - 1 - 12);
            occupancy.Clear(new[] { centre });
            Assert.AreEqual(0f, occupancy.Probability[centre]);
            Assert.AreEqual(1f, occupancy.Sum(), 1e-3f);

            occupancy.Clear(Enumerable.Range(0, occupancy.Probability.Length));
            Assert.IsFalse(occupancy.Active, "looked everywhere: nothing left to search");
        }

        [Test]
        public void TheSearch_FindsAnIntruderHiddenInARoom()
        {
            // The intruder slipped into the room of rows 3-7, columns 34-40, and keeps still
            var world = OneGuard(30, 9, new NVector2(-1f, 0f), out Guard guard);
            world.PlayerPosition = Cell(world.Map, 36, 4);
            guard.LastSeen = Cell(world.Map, 37, 8);
            guard.TimeSinceSeen = 3f;
            guard.Awareness = 1f;
            guard.State = GuardState.Chase;

            bool found = false;
            for (int i = 0; i < 30 * 20 && !found; i++)
            {
                world.Step(Dt, NVector2.Zero, false);
                found = guard.SeesPlayer;
            }
            Assert.IsTrue(found, "the probability flowed into the room, so the guard went in to look");
        }

        [Test]
        public void TheSearch_GivesUp_AndTheGuardsGoBackToTheirRounds()
        {
            var world = OneGuard(30, 9, new NVector2(-1f, 0f), out Guard guard);
            world.PlayerPosition = world.Map.Start;
            guard.LastSeen = Cell(world.Map, 40, 20);
            guard.TimeSinceSeen = 3f;
            guard.State = GuardState.Chase;
            world.SearchDuration = 5f;
            bool searched = false;
            for (int i = 0; i < 30 * 15; i++)
            {
                world.Step(Dt, NVector2.Zero, false);
                searched |= guard.State == GuardState.Search;
            }
            Assert.IsTrue(searched);
            Assert.AreEqual(GuardState.Patrol, guard.State);
            Assert.IsFalse(world.Occupancy.Active);
        }

        // ---------------------------------------------------------------- the whole game

        [Test]
        public void BeingCaught_SendsTheIntruderBackToTheStart()
        {
            var world = OneGuard(12, 9, new NVector2(1f, 0f), out Guard guard);
            world.PlayerPosition = guard.Position + new NVector2(1.5f, 0f);
            for (int i = 0; i < 300 && world.Caught == 0; i++) world.Step(Dt, NVector2.Zero, false);
            Assert.AreEqual(1, world.Caught);
            Assert.AreEqual(world.Map.Start, world.PlayerPosition);
        }

        [Test]
        public void TheAutopilot_CollectsTheCoinsAndEscapes()
        {
            var world = new StealthWorld { Autopilot = true };
            world.Guards.Clear();
            for (int i = 0; i < 30 * 120 && world.Escapes == 0; i++) world.Step(Dt, NVector2.Zero, false);
            Assert.AreEqual(1, world.Escapes);
        }

        [Test]
        public void TheAutopilot_SometimesGetsPastTheGuards()
        {
            var world = new StealthWorld { Autopilot = true };
            int searches = 0;
            for (int i = 0; i < 30 * 300; i++)
            {
                world.Step(Dt, NVector2.Zero, false);
                if (world.Guards.Exists(g => g.State == GuardState.Search)) searches++;
            }
            Assert.GreaterOrEqual(world.Escapes, 1, "it sneaks and hides");
            Assert.Greater(world.TimesSpotted, 0, "but the guards do spot it");
            Assert.Greater(searches, 0, "and lose it again, and search");
        }
    }
}

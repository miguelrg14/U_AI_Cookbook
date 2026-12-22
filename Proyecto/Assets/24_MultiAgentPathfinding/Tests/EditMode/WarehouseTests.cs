// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace AICookbook.MultiAgentPathfinding.Tests
{
    public class WarehouseTests
    {
        static Planner Make(int kind) => kind == 0 ? new Selfish() : kind == 1 ? (Planner)new Reservations() : new Pushing();
        static Warehouse Floor(int kind, int robots, int seed = 1) => new Warehouse(37, 24, robots, seed) { Planner = Make(kind) };

        [Test] public void EveryShelfAndStationCanBeReached()
        {
            var w = Floor(0, 0);
            var field = w.Distances(w.Stations[0]);
            foreach (int cell in w.Shelves) Assert.Less(field[cell], short.MaxValue);
            foreach (int cell in w.Stations) { Assert.IsFalse(w.Blocked[cell]); Assert.Less(field[cell], short.MaxValue); }
        }

        [Test] public void DistancesGrowOneByOneFromTheGoal()
        {
            var w = Floor(0, 0);
            int goal = w.Shelves[30];
            var field = w.Distances(goal);
            for (int cell = 0; cell < field.Length; cell++)
            {
                if (w.Blocked[cell]) continue;
                int best = int.MaxValue;
                for (int side = 0; side < 4; side++) { int to = w.Beside(cell, side); if (to >= 0) best = Math.Min(best, field[to]); }
                Assert.AreEqual(cell == goal ? 0 : best + 1, field[cell]);
            }
        }

        [TestCase(0, 120), TestCase(1, 120), TestCase(2, 200)]
        public void NobodyCrashes(int kind, int robots)
        {
            var w = Floor(kind, robots);
            var before = new int[robots];
            for (int beat = 0; beat < 300; beat++)
            {
                foreach (var r in w.Robots) before[r.Id] = r.Cell;
                w.Step();
                var cells = new HashSet<int>();
                foreach (var r in w.Robots)
                {
                    Assert.IsTrue(cells.Add(r.Cell), "two in one cell");
                    Assert.IsFalse(w.Blocked[r.Cell]);
                    Assert.AreEqual(r.Id, w.At[r.Cell]);
                    int dx = Math.Abs(r.Cell % 37 - before[r.Id] % 37), dy = Math.Abs(r.Cell / 37 - before[r.Id] / 37);
                    Assert.LessOrEqual(dx + dy, 1);
                }
                foreach (var a in w.Robots)
                    foreach (var b in w.Robots)
                        if (a.Id < b.Id) Assert.IsFalse(a.Cell == before[b.Id] && b.Cell == before[a.Id], "two have swapped places");
            }
        }

        [Test] public void PushingNeverAsksForACrash()
        {
            var w = Floor(2, 200);
            for (int i = 0; i < 400; i++) w.Step();
            Assert.AreEqual(0, w.Refused);
        }

        [Test] public void AloneEverybodyTakesTheShortestWay([Values(0, 1, 2)] int kind)
        {
            var w = Floor(kind, 1, 5);
            var r = w.Robots[0];
            for (int trip = 0; trip < 6; trip++)
            {
                int distance = w.Distances(r.Goal)[r.Cell], beats = 0;
                while (r.Busy == 0) { w.Step(); beats++; Assert.Less(beats, 200); }
                Assert.LessOrEqual(beats, Math.Max(1, distance));
                while (r.Busy > 0) w.Step();
            }
        }

        [Test] public void MakingSafeStopsSwapsAndThoseBehind()
        {
            var w = new Warehouse(37, 24, 3, 1);
            foreach (var r in w.Robots) w.At[r.Cell] = -1;
            for (int i = 0; i < 3; i++) { w.Robots[i].Cell = 5 + i; w.At[5 + i] = i; } // in a row along the bottom
            var next = new[] { 6, 7, 6 }; // 0 follows 1, but 1 and 2 want each other's place
            Assert.AreEqual(3, Warehouse.MakeSafe(w, next));
            CollectionAssert.AreEqual(new[] { 5, 6, 7 }, next);
            next = new[] { 6, 7, 8 }; // a train can move all at once
            Assert.AreEqual(0, Warehouse.MakeSafe(w, next));
            CollectionAssert.AreEqual(new[] { 6, 7, 8 }, next);
        }

        [Test] public void AgreeingDeliversFarMoreThanEachItsOwn()
        {
            var delivered = new int[3];
            for (int kind = 0; kind < 3; kind++)
            {
                var w = Floor(kind, 100);
                for (int i = 0; i < 600; i++) w.Step();
                delivered[kind] = w.Delivered;
            }
            Assert.Greater(delivered[1], delivered[0] * 5);
            Assert.Greater(delivered[2], delivered[0] * 5);
            Assert.Greater(delivered[1], delivered[2]); // with room to plan, planning wins
        }

        [Test] public void InACrowdPushingBeatsReserving()
        {
            Warehouse reserve = Floor(1, 200), push = Floor(2, 200);
            for (int i = 0; i < 600; i++) { reserve.Step(); push.Step(); }
            Assert.Greater(push.Delivered, reserve.Delivered * 1.5f);
        }

        [Test] public void PushingUndoesAJam()
        {
            var w = Floor(0, 100);
            for (int i = 0; i < 500; i++) w.Step();
            int jammed = w.Delivered;
            for (int i = 0; i < 200; i++) w.Step();
            int slow = w.Delivered - jammed;
            w.Planner = new Pushing();
            for (int i = 0; i < 100; i++) w.Step();
            int before = w.Delivered;
            for (int i = 0; i < 200; i++) w.Step();
            Assert.Greater(w.Delivered - before, slow * 5 + 50);
        }

        [Test] public void RobotsCanComeAndGo([Values(0, 1, 2)] int kind)
        {
            var w = Floor(kind, 30);
            for (int i = 0; i < 120; i++)
            {
                if (i % 3 == 0) Assert.IsTrue(w.Add());
                if (i % 5 == 0) w.RemoveLast();
                w.Step();
            }
            int seen = 0;
            foreach (int id in w.At) if (id >= 0) seen++;
            Assert.AreEqual(w.Robots.Count, seen);
        }
    }
}

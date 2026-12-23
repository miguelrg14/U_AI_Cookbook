// Miguel Rodríguez Gallego
using System;
using System.Linq;
using NUnit.Framework;

namespace AICookbook.PlanetRoutes.Tests
{
    public class PlanetTests
    {
        static Planet World(int seed, int fine = 24) { var p = new Planet(fine); p.Grow(seed); return p; }

        [Test]
        public void ItIsHexagonsAndTwelvePentagons()
        {
            foreach (int n in new[] { 1, 5, 24 }) { var p = new Planet(n); Assert.AreEqual(10 * n * n + 2, p.Count); Assert.AreEqual(12, Enumerable.Range(0, p.Count).Count(i => p.Near[i * 6 + 5] < 0)); for (int i = 0; i < p.Count; i++) for (int k = 0; k < 6; k++) { int q = p.Near[i * 6 + k]; if (q < 0) continue; Assert.IsTrue(Enumerable.Range(0, 6).Any(j => p.Near[q * 6 + j] == i)); int next = p.Near[i * 6 + (k + 1) % 6]; if (next < 0) next = p.Near[i * 6]; Assert.IsTrue(Enumerable.Range(0, 6).Any(j => p.Near[q * 6 + j] == next), "in order around it"); } }
        }

        [Test]
        public void EveryPointIsInItsNearestCell()
        {
            var p = new Planet(16); var r = new Random(1); for (int i = 0; i < 300; i++) { var v = System.Numerics.Vector3.Normalize(new System.Numerics.Vector3((float)r.NextDouble() - 0.5f, (float)r.NextDouble() - 0.5f, (float)r.NextDouble() - 0.5f)); int best = 0; for (int c = 0; c < p.Count; c++) if (System.Numerics.Vector3.Dot(p.At[c], v) > System.Numerics.Vector3.Dot(p.At[best], v)) best = c; Assert.AreEqual(best, p.Cell(v, r.Next(p.Count))); }
        }

        [Test]
        public void WithNothingInTheWayItIsAGreatCircle()
        {
            var p = new Planet(24); for (int i = 0; i < p.Count; i++) p.Height[i] = -1f; var t = new Router(p); var r = new Random(2); for (int i = 0; i < 60; i++) { int a = r.Next(p.Count), b = r.Next(p.Count); if (a == b) continue; var w = t.Find(Who.Ship, a, b); float d = Planet.Angle(p.At[a], p.At[b]); Assert.AreEqual(d, w.Cost, d * 1e-3f); Assert.AreEqual(2, w.Corners.Length); Assert.GreaterOrEqual(w.CellCost, d * 0.9999f); }
        }

        [Test]
        public void TheThreeGuessesFindTheSameWay()
        {
            for (int seed = 1; seed <= 4; seed++) { var p = World(seed); var t = new Router(p); var trade = new Trade(p, t, seed); while (!trade.Measure(5)) { } Assert.IsTrue(t.Marked); int[] sum = new int[3]; foreach (int a in trade.Ports) foreach (int b in trade.Ports) { if (a == b) continue; float cost = 0f; for (int g = 0; g < 3; g++) { var w = t.Find(Who.Ship, a, b, (Guess)g, false); sum[g] += w.Looked; if (g == 0) cost = w.CellCost; else Assert.AreEqual(cost, w.CellCost, 1e-3f); } } Assert.Less(sum[1], sum[0] * 0.6f); Assert.Less(sum[2], sum[1] * 0.4f); }
        }

        [Test]
        public void ThePulledStringIsShorterAndNeverTouchesLand()
        {
            for (int seed = 1; seed <= 4; seed++) { var p = World(seed); var t = new Router(p); var trade = new Trade(p, t, seed); float cells = 0f, pulled = 0f; foreach (int a in trade.Ports) foreach (int b in trade.Ports) { if (a >= b) continue; var w = t.Find(Who.Ship, a, b); Assert.LessOrEqual(w.Cost, w.CellCost + 1e-4f); Assert.GreaterOrEqual(w.Cost, Planet.Angle(p.At[a], p.At[b]) * 0.9999f); Assert.AreEqual(w.Cost, w.Length, 2e-3f); cells += w.CellCost; pulled += w.Cost; for (int i = 1; i < w.Corners.Length; i++) for (int k = 0; k <= 40; k++) { var v = Planet.Between(w.Corners[i - 1], w.Corners[i], k / 40f); int c = p.Cell(v, a); if (!p.Sea(c)) Assert.IsTrue(Enumerable.Range(0, 6).Any(j => p.Near[c * 6 + j] >= 0 && p.Sea(p.Near[c * 6 + j])) && Planet.Angle(v, p.At[c]) > p.Width * 0.35f, "only its very edge"); } } Assert.Less(pulled, cells * 0.96f); }
        }

        [Test]
        public void TheOnesOnFootGoAroundMountains()
        {
            var p = new Planet(24); for (int i = 0; i < p.Count; i++) p.Height[i] = 0.05f; int a = p.Cell(new System.Numerics.Vector3(1f, 0f, 0f), 0), b = p.Cell(System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(0.3f, 0f, 1f)), 0); var t = new Router(p); var flat = t.Find(Who.Walker, a, b); for (int i = 0; i < p.Count; i++) if (Math.Abs(p.At[i].Y) < 0.18f && p.At[i].X > 0.6f && p.At[i].Z > 0.5f) p.Height[i] = 0.9f;
            var w = t.Find(Who.Walker, a, b); Assert.Greater(w.Length, flat.Length * 1.01f); Assert.Less(w.Cost, t.Straight(Who.Walker, p.At[a], p.At[b], a)); foreach (var c in w.Corners) Assert.Less(p.Height[p.Cell(c, a)], 0.5f); Assert.IsFalse(t.Find(Who.Ship, a, b).Found);
        }

        [Test]
        public void ACanalSavesWhatItPromises()
        {
            int some = 0; for (int seed = 1; seed <= 5; seed++) { var p = World(seed); var trade = new Trade(p, new Router(p), seed); while (!trade.Measure(99)) { } float before = trade.Total(); var c = trade.Dig(); if (c.Land.Length == 0) continue; some++; Assert.LessOrEqual(c.Land.Length, 7); foreach (int i in c.Land) { Assert.IsFalse(p.Sea(i)); p.Set(i, -0.1f); } Assert.IsFalse(trade.Measured); while (!trade.Measure(3)) { } float saved = before - trade.Total(); Assert.GreaterOrEqual(saved, c.Saves - 0.01f); Assert.AreEqual(c.Saves, saved, c.Saves * 0.15f + 0.01f); } Assert.GreaterOrEqual(some, 3);
        }

        [Test]
        public void ShipsArriveAndStayOnTheWater()
        {
            var p = World(3); var trade = new Trade(p, new Router(p), 3); while (!trade.Measure(99)) { } int dry = 0, seen = 0; for (int i = 0; i < 1500; i++) { trade.Plan(2); trade.Step(0.05f); if (i % 10 == 0) foreach (var s in trade.Ships) { seen++; if (!p.Sea(p.Cell(s.At, 0))) dry++; } } Assert.Greater(trade.Arrived, 30); Assert.Less(dry, seen * 0.02f);
            foreach (int i in trade.Dig().Land) p.Set(i, -0.1f); trade.Changed(); while (!trade.Measure(1)) { } while (trade.Waiting > 0) trade.Plan(3); Assert.IsTrue(trade.Ships.All(s => s.Route != null && s.Route.Found));
        }
    }
}

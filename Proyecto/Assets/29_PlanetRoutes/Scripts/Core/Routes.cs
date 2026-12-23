// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.PlanetRoutes
{
    /// <summary> Who travels: only by sea, only by land, or anywhere at a price </summary>
    public enum Who { Ship, Walker, Both }

    /// <summary> How the next cell to look at is chosen: the nearest to the start, the one that could lead to the shortest way, or the same with a better guess </summary>
    public enum Guess { None, Arc, Marks }

    public sealed class Route
    {
        /// <summary> Cell by cell, as the search gives it </summary>
        public int[] Cells = new int[0];
        /// <summary> The corners that are left after pulling the string. Between two of them, an arc of a great circle </summary>
        public Vector3[] Corners = new Vector3[0];
        public float CellCost, Cost, Length; // of the cells, of the corners, and how long it is, in radians
        public int Looked; public bool Found => Cells.Length > 0;
    }

    /// <summary> Shortest ways on the ball: A* from cell to cell, and then a string pulled tight over what it found </summary>
    public sealed class Router
    {
        public readonly Planet Planet;
        readonly float[] cost, total; readonly int[] from, stamp; readonly bool[] shut; int now; readonly Heap open = new Heap();
        /// <summary> In which place each cell was looked at in the last search, or -1 </summary>
        public readonly int[] Order;

        public Router(Planet planet) { Planet = planet; int n = planet.Count; cost = new float[n]; total = new float[n]; from = new int[n]; stamp = new int[n]; shut = new bool[n]; Order = new int[n]; for (int i = 0; i < n; i++) Order[i] = -1; }

        /// <summary> What a stretch costs for its length. Never less than one, so an arc of a great circle never promises too much </summary>
        public float Price(Who who, int cell)
        {
            float h = Planet.Height[cell]; bool sea = h < 0f; float land = h < 0.16f ? 1f : h < 0.4f ? 1f + (h - 0.16f) * 5f : 2.2f + (h - 0.4f) * 9f;
            return who switch { Who.Ship => sea ? 1f : float.PositiveInfinity, Who.Walker => sea ? float.PositiveInfinity : land, _ => sea ? 1f : 1f + land };
        }

        // ───────────────────────────── From cell to cell ─────────────────────────────

        public Route Find(Who who, int start, int goal, Guess guess = Guess.Arc, bool pull = true)
        {
            var r = new Route(); for (int i = 0; i < Order.Length; i++) Order[i] = -1; if (float.IsInfinity(Price(who, start)) || float.IsInfinity(Price(who, goal))) return r;
            if (guess == Guess.Marks && (who != Who.Ship || marks == null || marksOf != Planet.Version)) guess = Guess.Arc; var to = Planet.At[goal]; float Left(int c) { if (guess == Guess.None) return 0f; float best = Planet.Angle(Planet.At[c], to); if (guess == Guess.Marks) foreach (var m in marks) { float d = MathF.Abs(m[c] - m[goal]); if (d > best && !float.IsInfinity(d)) best = d - 1e-4f; } return best; }
            now++; open.Clear(); stamp[start] = now; cost[start] = 0f; from[start] = -1; shut[start] = false; open.Push(start, Left(start));
            while (open.Count > 0)
            {
                int c = open.Pop(); if (shut[c]) continue; shut[c] = true; Order[c] = r.Looked++; if (c == goal) break; float here = Price(who, c);
                for (int k = 0; k < 6; k++)
                {
                    int n = Planet.Near[c * 6 + k]; if (n < 0 || stamp[n] == now && shut[n]) continue; float there = Price(who, n); if (float.IsInfinity(there)) continue; float d = cost[c] + Planet.Far[c * 6 + k] * (here + there) * 0.5f;
                    if (stamp[n] == now && cost[n] <= d) continue; if (stamp[n] != now) { stamp[n] = now; shut[n] = false; } cost[n] = d; from[n] = c; open.Push(n, d + Left(n));
                }
            }
            if (stamp[goal] != now || !shut[goal]) return r; var l = new List<int>(); for (int c = goal; c >= 0; c = from[c]) l.Add(c); l.Reverse(); r.Cells = l.ToArray(); r.CellCost = cost[goal]; if (pull) Pull(who, r); else { r.Corners = new Vector3[l.Count]; for (int i = 0; i < l.Count; i++) r.Corners[i] = Planet.At[l[i]]; r.Cost = r.CellCost; }
            for (int i = 1; i < r.Corners.Length; i++) r.Length += Planet.Angle(r.Corners[i - 1], r.Corners[i]); return r;
        }

        /// <summary> How far each cell is from one, for everybody at once </summary>
        public float[] Spread(Who who, int start)
        {
            var d = new float[Planet.Count]; for (int i = 0; i < d.Length; i++) d[i] = float.PositiveInfinity; var h = new Heap(); d[start] = 0f; h.Push(start, 0f);
            while (h.Count > 0) { int c = h.Pop(out float was); if (was > d[c]) continue; float here = Price(who, c); for (int k = 0; k < 6; k++) { int n = Planet.Near[c * 6 + k]; if (n < 0) continue; float t = d[c] + Planet.Far[c * 6 + k] * (here + Price(who, n)) * 0.5f; if (t < d[n]) { d[n] = t; h.Push(n, t); } } }
            return d;
        }

        float[][] marks; int marksOf;
        /// <summary> Known distances from some ports. If one is 5 from here and 9 from there, there are at least 4 between them, whatever is in the way </summary>
        public void Learn(float[][] fromPorts) { marks = fromPorts; marksOf = Planet.Version; }
        public bool Marked => marks != null && marksOf == Planet.Version;

        // ───────────────────────────── The string ─────────────────────────────

        /// <summary> What it costs to go straight, by the great circle. Infinite when something is in the way </summary>
        public float Straight(Who who, Vector3 a, Vector3 b, int near, float enough = float.PositiveInfinity)
        {
            float w = Planet.Angle(a, b); int n = Math.Max(1, (int)MathF.Ceiling(w / (Planet.Width * 0.3f))); float s = 0f, step = w / n; int c = near; if (w >= enough) return float.PositiveInfinity;
            for (int i = 0; i < n; i++) { c = Planet.Cell(Planet.Between(a, b, (i + 0.5f) / n), c); s += Price(who, c) * step; if (s > enough) return float.PositiveInfinity; } return s;
        }

        const float Slack = 1e-5f; // rounding: a corner that saves less than 60 m is no corner

        void Pull(Who who, Route r)
        {
            // The best choice of corners among the cells of the way: the cost of each is the best of coming straight from any of those before
            int n = r.Cells.Length; if (n == 1) { r.Corners = new[] { Planet.At[r.Cells[0]] }; return; } var best = new float[n]; var back = new int[n];
            for (int j = 1; j < n; j++) { best[j] = float.PositiveInfinity; for (int i = j - 1; i >= 0; i--) { float d = Straight(who, Planet.At[r.Cells[i]], Planet.At[r.Cells[j]], r.Cells[i], best[j] - best[i]); if (best[i] + d < best[j]) { best[j] = best[i] + d; back[j] = i; } } if (float.IsInfinity(best[j])) { best[j] = best[j - 1] + (Planet.Angle(Planet.At[r.Cells[j - 1]], Planet.At[r.Cells[j]])) * (Price(who, r.Cells[j - 1]) + Price(who, r.Cells[j])) * 0.5f; back[j] = j - 1; } }
            var l = new List<int>(); for (int c = n - 1; ; c = back[c]) { l.Add(r.Cells[c]); if (c == 0) break; } l.Reverse(); r.Cost = best[n - 1];
            // Each corner tries the cells around it
            for (int turn = 0; turn < 12; turn++)
            {
                bool any = false; for (int i = 1; i < l.Count - 1; i++)
                {
                    Vector3 a = Planet.At[l[i - 1]], b = Planet.At[l[i + 1]]; float was = Straight(who, a, Planet.At[l[i]], l[i - 1]) + Straight(who, Planet.At[l[i]], b, l[i]), all = Straight(who, a, b, l[i - 1], was + Slack); if (float.IsInfinity(was)) continue; if (all <= was + Slack) { r.Cost += all - was; l.RemoveAt(i--); any = true; continue; }
                    int to = -1; for (int k = 0; k < 6; k++) { int c = Planet.Near[l[i] * 6 + k]; if (c < 0) continue; float d = Straight(who, a, Planet.At[c], l[i - 1], was); if (float.IsInfinity(d)) continue; d += Straight(who, Planet.At[c], b, c, was - d); if (d < was - 1e-6f) { r.Cost += d - was; was = d; to = c; } } if (to >= 0) { l[i] = to; any = true; }
                }
                if (!any) break;
            }
            r.Corners = new Vector3[l.Count]; for (int i = 0; i < l.Count; i++) r.Corners[i] = Planet.At[l[i]];
        }

        sealed class Heap
        {
            int[] item = new int[1024]; float[] key = new float[1024]; public int Count { get; private set; } public void Clear() => Count = 0;
            public void Push(int c, float k) { if (Count == item.Length) { Array.Resize(ref item, Count * 2); Array.Resize(ref key, Count * 2); } int i = Count++; while (i > 0) { int p = (i - 1) >> 1; if (key[p] <= k) break; item[i] = item[p]; key[i] = key[p]; i = p; } item[i] = c; key[i] = k; }
            public int Pop() => Pop(out _);
            public int Pop(out float k) { int top = item[0]; k = key[0]; int c = item[--Count]; float q = key[Count]; int i = 0; while (true) { int s = i * 2 + 1; if (s >= Count) break; if (s + 1 < Count && key[s + 1] < key[s]) s++; if (key[s] >= q) break; item[i] = item[s]; key[i] = key[s]; i = s; } item[i] = c; key[i] = q; return top; }
        }
    }
}

// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace AICookbook.MultiAgentPathfinding
{
    /// <summary> Each one takes its shortest way and waits if somebody is there. After a while it steps aside at random </summary>
    public sealed class Selfish : Planner
    {
        public override void Plan(Warehouse w, int[] next)
        {
            foreach (var r in w.Robots)
            {
                next[r.Id] = r.Cell;
                if (r.Busy > 0) continue;
                if (r.Still >= 3 && w.Random.Next(3) == 0)
                {
                    int to = w.Beside(r.Cell, w.Random.Next(4));
                    if (to >= 0) next[r.Id] = to;
                    continue;
                }
                var field = w.Distances(r.Goal);
                for (int side = 0; side < 4; side++)
                {
                    int to = w.Beside(r.Cell, side);
                    if (to >= 0 && field[to] < field[r.Cell]) { next[r.Id] = to; break; }
                }
            }
        }
    }

    /// <summary>
    ///     Cooperative A* with a window: robots plan one after another over cells and beats, and book each cell for the beat
    ///     they will be in it. The next ones plan around what is booked. Everybody plans again every few beats, in another order.
    /// </summary>
    public sealed class Reservations : Planner
    {
        public readonly int Window, Again;

        int cells, first;
        int[] booked = new int[0], cost = new int[0], from = new int[0], stamp = new int[0];
        int search;
        readonly List<int[]> plans = new List<int[]>();
        readonly List<int> goals = new List<int>();
        List<int>[] open;
        int beat = -1, turn;

        public Reservations(int window = 16, int again = 5) { Window = window; Again = again; }

        public override void Plan(Warehouse w, int[] next)
        {
            int n = w.Robots.Count;
            bool all = beat < 0 || cells != w.At.Length || plans.Count != n || beat >= Again;
            if (all)
            {
                cells = w.At.Length;
                if (booked.Length != cells * (Window + 1))
                {
                    booked = new int[cells * (Window + 1)]; cost = new int[booked.Length]; from = new int[booked.Length]; stamp = new int[booked.Length];
                }
                for (int i = 0; i < booked.Length; i++) booked[i] = -1;
                plans.Clear(); goals.Clear();
                for (int i = 0; i < n; i++) { plans.Add(null); goals.Add(-1); }
                beat = 0;
                // Those loading cannot move, so everybody has to know it from the start
                foreach (var r in w.Robots) if (r.Busy > 0) Book(w, r);
                first = (first + 7) % Math.Max(1, n);
                // First those who have been blocked for long; the rest take turns
                foreach (var r in w.Robots) if (r.Busy == 0 && r.Still >= Again) Book(w, r);
                for (int i = 0; i < n; i++)
                {
                    var r = w.Robots[(first + i) % n];
                    if (plans[r.Id] == null) Book(w, r);
                }
            }
            else
                foreach (var r in w.Robots)
                    if (goals[r.Id] != r.Goal || plans[r.Id][beat] != r.Cell) { Free(r.Id); Book(w, r); }

            foreach (var r in w.Robots) next[r.Id] = r.Busy > 0 ? r.Cell : plans[r.Id][beat + 1];
            beat++;
        }

        void Free(int id)
        {
            for (int t = beat; t <= Window; t++)
            {
                int i = t * cells + plans[id][t];
                if (booked[i] == id) booked[i] = -1;
            }
        }

        void Book(Warehouse w, Robot r)
        {
            var plan = plans[r.Id] ?? new int[Window + 1];
            goals[r.Id] = r.Goal;
            Search(w, r, plan);
            plans[r.Id] = plan;
            for (int t = beat; t <= Window; t++)
            {
                int i = t * cells + plan[t];
                if (booked[i] < 0) booked[i] = r.Id;
            }
        }

        /// <summary> A* where a place is a cell at a given beat, so waiting is one more move </summary>
        void Search(Warehouse w, Robot r, int[] plan)
        {
            for (int t = beat; t <= Window; t++) plan[t] = r.Cell;
            var field = w.Distances(r.Goal);
            if (field[r.Cell] == short.MaxValue) return;
            search++;
            // Costs are whole numbers and hardly grow, so the open list can be a row of buckets
            int buckets = Window * 2 + 4;
            if (open == null) { open = new List<int>[buckets]; for (int i = 0; i < buckets; i++) open[i] = new List<int>(); }
            foreach (var bucket in open) bucket.Clear();
            int start = beat * cells + r.Cell, baseCost = field[r.Cell], end = -1;
            cost[start] = 0; from[start] = -1; stamp[start] = search;
            open[0].Add(start);
            int hold = beat + r.Busy; // while loading it has to stay
            for (int b = 0; b < buckets && end < 0; b++)
                while (open[b].Count > 0)
                {
                    int at = open[b][open[b].Count - 1];
                    open[b].RemoveAt(open[b].Count - 1);
                    int t = at / cells, cell = at % cells;
                    if (cost[at] + field[cell] - baseCost != b) continue; // a cheaper way here was found later
                    if (t == Window) { end = at; break; }
                    for (int side = 0; side < 5; side++)
                    {
                        int to = side == 4 ? cell : w.Beside(cell, side);
                        if (to < 0 || t < hold && side != 4) continue;
                        int i = (t + 1) * cells + to;
                        if (booked[i] >= 0 && booked[i] != r.Id) continue;
                        int crossing = booked[t * cells + to];
                        if (side != 4 && crossing >= 0 && crossing != r.Id && booked[(t + 1) * cells + cell] == crossing) continue;
                        int c = cost[at] + (side == 4 && cell == r.Goal ? 0 : 1);
                        if (stamp[i] == search && cost[i] <= c) continue;
                        stamp[i] = search; cost[i] = c; from[i] = at;
                        int f = c + field[to] - baseCost;
                        if (f < buckets) open[f].Add(i);
                    }
                }
            for (int i = end; i >= 0; i = from[i]) plan[i / cells] = i % cells;
        }

        public override void Route(Warehouse w, Robot r, List<int> route)
        {
            route.Clear();
            if (r.Id >= plans.Count || plans[r.Id] == null) return;
            for (int t = beat + 1; t <= Window; t++) route.Add(plans[r.Id][t]);
        }
    }

    /// <summary>
    ///     PIBT: only the next beat is decided. The one that has waited longest chooses first; whoever is in its way inherits
    ///     its priority and has to move out, pushing others if needed. If that cannot be done, it tries its next best cell.
    /// </summary>
    public sealed class Pushing : Planner
    {
        int[] taken = new int[0], result;
        bool[] decided = new bool[0];
        float[] luck = new float[0];
        readonly List<Robot> order = new List<Robot>();
        Warehouse w;

        /// <summary> Who asked each robot to move in the last beat, or -1 </summary>
        public int[] PushedBy = new int[0];

        public override void Plan(Warehouse warehouse, int[] next)
        {
            w = warehouse; result = next;
            int n = w.Robots.Count;
            if (taken.Length != w.At.Length) taken = new int[w.At.Length];
            if (decided.Length != n)
            {
                decided = new bool[n]; PushedBy = new int[n]; luck = new float[n];
                for (int i = 0; i < n; i++) luck[i] = (float)w.Random.NextDouble();
            }
            for (int i = 0; i < taken.Length; i++) taken[i] = -1;
            order.Clear();
            foreach (var r in w.Robots)
            {
                decided[r.Id] = false; PushedBy[r.Id] = -1;
                if (r.Busy > 0) { taken[r.Cell] = r.Id; next[r.Id] = r.Cell; decided[r.Id] = true; }
                else order.Add(r);
            }
            order.Sort((a, b) => (b.Since + luck[b.Id]).CompareTo(a.Since + luck[a.Id]));
            foreach (var r in order) if (!decided[r.Id]) Decide(r, null);
        }

        bool Decide(Robot r, Robot pusher)
        {
            decided[r.Id] = true;
            var field = w.Distances(r.Goal);
            Span<int> options = stackalloc int[5];
            Span<float> scores = stackalloc float[5];
            int count = 0;
            for (int side = 0; side < 5; side++)
            {
                int to = side == 4 ? r.Cell : w.Beside(r.Cell, side);
                if (to < 0) continue;
                // Nearer first; between equals, the free one, and then by luck
                float score = field[to] + (w.At[to] >= 0 && to != r.Cell ? 0.5f : 0f) + (float)w.Random.NextDouble() * 0.4f;
                int k = count++;
                while (k > 0 && scores[k - 1] > score) { scores[k] = scores[k - 1]; options[k] = options[k - 1]; k--; }
                scores[k] = score; options[k] = to;
            }
            for (int k = 0; k < count; k++)
            {
                int to = options[k];
                if (taken[to] >= 0 || pusher != null && to == pusher.Cell) continue;
                taken[to] = r.Id; result[r.Id] = to;
                int other = w.At[to];
                if (other >= 0 && other != r.Id && !decided[other])
                {
                    PushedBy[other] = r.Id;
                    if (!Decide(w.Robots[other], r)) continue; // it could not leave and has kept the cell
                }
                return true;
            }
            taken[r.Cell] = r.Id; result[r.Id] = r.Cell;
            return false;
        }
    }
}

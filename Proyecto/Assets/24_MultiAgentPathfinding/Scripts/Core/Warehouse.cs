// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace AICookbook.MultiAgentPathfinding
{
    public sealed class Robot
    {
        public int Id, Cell, Before, Goal;
        /// <summary> Going to a station with a box, or to a shelf to fetch one </summary>
        public bool Loaded;
        /// <summary> Beats left at the goal to load or unload </summary>
        public int Busy;
        /// <summary> Beats since it was given its goal, and beats in a row without moving </summary>
        public int Since, Still;
        public int Delivered;
    }

    /// <summary>
    ///     A floor of square cells with shelves on it, and robots that take boxes from the shelves to the stations. Everybody
    ///     moves at once, one cell per beat. Two robots can never be in one cell, nor swap places.
    /// </summary>
    public sealed class Warehouse
    {
        public readonly int Width, Height;
        public readonly bool[] Blocked;
        public readonly List<int> Stations = new List<int>(), Shelves = new List<int>();
        public readonly List<Robot> Robots = new List<Robot>();
        /// <summary> The robot in each cell, or -1 </summary>
        public readonly int[] At;
        /// <summary> How much robots have been waiting in each cell lately </summary>
        public readonly float[] Waits;

        public int Beat { get; private set; }
        public int Delivered { get; private set; }
        public int Moved { get; private set; }
        /// <summary> Moves that the planner asked for and could not be done without a crash </summary>
        public int Refused { get; private set; }
        public Planner Planner;
        public readonly Random Random;

        readonly Dictionary<int, short[]> fields = new Dictionary<int, short[]>();
        readonly List<int> queue = new List<int>();
        int[] next = new int[0];

        /// <summary> Shelves are in blocks two cells deep, with corridors one cell wide between them </summary>
        public Warehouse(int width, int height, int robots, int seed, int blockLength = 5)
        {
            Width = width; Height = height;
            Blocked = new bool[width * height]; At = new int[width * height]; Waits = new float[width * height];
            Random = new Random(seed);
            for (int i = 0; i < At.Length; i++) At[i] = -1;

            for (int y = 2; y + 1 < height - 2; y += 3)
                for (int x = 4; x + blockLength <= width - 4; x += blockLength + 1)
                    for (int k = 0; k < blockLength; k++) Blocked[y * width + x + k] = Blocked[(y + 1) * width + x + k] = true;
            for (int y = 2; y < height - 2; y += 3) { Stations.Add(y * width); Stations.Add(y * width + width - 1); }
            // A shelf is served from the corridor next to it
            for (int i = 0; i < Blocked.Length; i++)
                if (!Blocked[i] && (Is(i, 0, 1) || Is(i, 0, -1))) Shelves.Add(i);
            for (int i = 0; i < robots; i++) Add();
        }

        bool Is(int cell, int dx, int dy)
        {
            int x = cell % Width + dx, y = cell / Width + dy;
            return x >= 0 && y >= 0 && x < Width && y < Height && Blocked[y * Width + x];
        }

        public bool Add()
        {
            for (int tries = 0; tries < 2000; tries++)
            {
                int cell = Random.Next(At.Length);
                if (Blocked[cell] || At[cell] >= 0) continue;
                var r = new Robot { Id = Robots.Count, Cell = cell, Before = cell };
                At[cell] = r.Id;
                Robots.Add(r);
                NewGoal(r);
                return true;
            }
            return false;
        }

        public void RemoveLast()
        {
            var r = Robots[Robots.Count - 1];
            At[r.Cell] = -1;
            Robots.RemoveAt(r.Id);
        }

        void NewGoal(Robot r)
        {
            r.Goal = r.Loaded ? Stations[Random.Next(Stations.Count)] : Shelves[Random.Next(Shelves.Count)];
            r.Since = 0;
        }

        /// <summary> The cell to that side (0 right, 1 up, 2 left, 3 down), or -1 if it is a shelf or outside </summary>
        public int Beside(int cell, int side)
        {
            int x = cell % Width, y = cell / Width;
            switch (side)
            {
                case 0: if (++x >= Width) return -1; break;
                case 1: if (++y >= Height) return -1; break;
                case 2: if (--x < 0) return -1; break;
                default: if (--y < 0) return -1; break;
            }
            int to = y * Width + x;
            return Blocked[to] ? -1 : to;
        }

        /// <summary> Steps from every cell to a goal, ignoring the robots. Goals repeat, so each field is kept </summary>
        public short[] Distances(int goal)
        {
            if (fields.TryGetValue(goal, out var field)) return field;
            field = new short[At.Length];
            for (int i = 0; i < field.Length; i++) field[i] = short.MaxValue;
            field[goal] = 0;
            queue.Clear(); queue.Add(goal);
            for (int i = 0; i < queue.Count; i++)
                for (int side = 0; side < 4; side++)
                {
                    int to = Beside(queue[i], side);
                    if (to < 0 || field[to] != short.MaxValue) continue;
                    field[to] = (short)(field[queue[i]] + 1);
                    queue.Add(to);
                }
            fields.Add(goal, field);
            return field;
        }

        public void Step()
        {
            if (next.Length != Robots.Count) next = new int[Robots.Count];
            Planner.Plan(this, next);
            Refused += MakeSafe(this, next);

            foreach (var r in Robots) At[r.Cell] = -1;
            foreach (var r in Robots)
            {
                r.Before = r.Cell; r.Cell = next[r.Id];
                At[r.Cell] = r.Id;
                r.Since++;
                if (r.Cell != r.Before) { r.Still = 0; Moved++; }
                else if (r.Busy == 0) { r.Still++; Waits[r.Cell] += 1f; }
                if (r.Busy > 0) { if (--r.Busy == 0) { r.Loaded = !r.Loaded; NewGoal(r); } }
                else if (r.Cell == r.Goal)
                {
                    r.Busy = 2;
                    if (r.Loaded) { r.Delivered++; Delivered++; }
                }
            }
            for (int i = 0; i < Waits.Length; i++) Waits[i] *= 0.97f;
            Beat++;
        }

        /// <summary>
        ///     Cancels the moves that would crash, until none is left: those who cannot go stay where they are, and that may
        ///     block those behind. Returns how many were cancelled.
        /// </summary>
        public static int MakeSafe(Warehouse w, int[] next)
        {
            int cancelled = 0;
            var taken = w.taken;
            if (taken.Length != w.At.Length) taken = w.taken = new int[w.At.Length];
            bool again = true;
            while (again)
            {
                again = false;
                for (int i = 0; i < taken.Length; i++) taken[i] = -1;
                // Whoever stays has the first right to its cell
                foreach (var r in w.Robots) if (next[r.Id] == r.Cell) taken[r.Cell] = r.Id;
                foreach (var r in w.Robots)
                {
                    int to = next[r.Id];
                    if (to == r.Cell) continue;
                    int other = w.At[to];
                    if (taken[to] < 0 && (other < 0 || next[other] != r.Cell)) { taken[to] = r.Id; continue; }
                    next[r.Id] = r.Cell;
                    cancelled++; again = true;
                }
            }
            return cancelled;
        }
        int[] taken = new int[0];
    }

    /// <summary> Says to which cell each robot goes in the next beat </summary>
    public abstract class Planner
    {
        public abstract void Plan(Warehouse w, int[] next);
        /// <summary> The cells a robot means to go through, from the next one on, for drawing </summary>
        public virtual void Route(Warehouse w, Robot r, List<int> cells)
        {
            cells.Clear();
            var field = w.Distances(r.Goal);
            for (int cell = r.Cell; cell != r.Goal && cells.Count < 200;)
            {
                int best = -1;
                for (int side = 0; side < 4; side++)
                {
                    int to = w.Beside(cell, side);
                    if (to >= 0 && field[to] < field[cell]) { best = to; break; }
                }
                if (best < 0) return;
                cells.Add(cell = best);
            }
        }
    }
}

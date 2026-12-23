// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using AICookbook.Chess;

namespace AICookbook.ChessProblems
{
    /// <summary>
    ///     A lone knight: how many moves to every square (breadth first), around blocked and guarded squares, and the tour
    ///     that visits all sixty-four (always go where there are fewest ways on, and go back if that gets stuck).
    /// </summary>
    public static class Knight
    {
        public const int Free = 0, Block = 1;

        /// <summary> Moves needed to reach each square, -1 if it cannot be done </summary>
        public static int[] Distances(int from, bool[] closed)
        {
            var far = new int[64]; for (int i = 0; i < 64; i++) far[i] = -1;
            var queue = new Queue<int>(); queue.Enqueue(from); far[from] = 0;
            while (queue.Count > 0)
            {
                int s = queue.Dequeue();
                foreach (int to in Attacks.Knight[s])
                    if (far[to] < 0 && !closed[to]) { far[to] = far[s] + 1; queue.Enqueue(to); }
            }
            return far;
        }

        /// <summary> A shortest way from where the distances were counted to <paramref name="to"/> (both ends included) </summary>
        public static List<int> Path(int[] far, int to)
        {
            var path = new List<int>(); if (far[to] < 0) return path;
            path.Add(to);
            while (far[to] > 0)
                foreach (int s in Attacks.Knight[to])
                    if (far[s] == far[to] - 1) { to = s; path.Add(s); break; }
            path.Reverse();
            return path;
        }

        /// <summary>
        ///     Squares the knight may not land on. The field holds 0 (empty), <see cref="Block"/> or a black bishop, rook or
        ///     queen (its piece type). A guard can be taken only if no other guard defends it; guards never move.
        /// </summary>
        public static bool[] Closed(int[] field)
        {
            var closed = new bool[64];
            for (int s = 0; s < 64; s++)
            {
                if (field[s] == Block) closed[s] = true;
                if (field[s] <= Block) continue;
                for (int d = field[s] == Piece.Bishop ? 4 : 0; d < (field[s] == Piece.Rook ? 4 : 8); d++)
                    foreach (int to in Attacks.Rays[s][d]) { closed[to] = true; if (field[to] != Free) break; }
            }
            return closed;
        }

        /// <summary> Squares in the order a tour visits them, or null if none was found within the budget </summary>
        public static int[] Tour(int from, int seed, int budget)
        {
            var random = new Random(seed); var path = new int[64]; var seen = new bool[64];
            int Onward(int s) { int n = 0; foreach (int to in Attacks.Knight[s]) if (!seen[to]) n++; return n; }
            bool Go(int s, int depth)
            {
                path[depth] = s; if (depth == 63) return true;
                if (budget-- <= 0) return false;
                seen[s] = true;
                var next = new List<(int rank, int square)>();
                foreach (int to in Attacks.Knight[s]) if (!seen[to]) next.Add((Onward(to) * 1000 + random.Next(1000), to));
                next.Sort();
                foreach (var (_, to) in next) if (Go(to, depth + 1)) return true;
                seen[s] = false;
                return false;
            }
            return Go(from, 0) ? path : null;
        }
    }
}

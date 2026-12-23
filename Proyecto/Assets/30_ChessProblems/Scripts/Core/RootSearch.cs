// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using AICookbook.Chess;

namespace AICookbook.ChessProblems
{
    /// <summary>
    ///     How many keys a position has, one defence at a time so that it can be spread over several frames.
    ///     It stops as soon as the position cannot be a problem: a quicker mate, or more than three keys.
    /// </summary>
    public sealed class RootSearch
    {
        readonly MateSolver solver;
        readonly List<Move> moves = new List<Move>(256), replies = new List<Move>(256);
        Position position; Move current, killer; int n, next, reply, count, cap;

        public int KeyCount { get; private set; }
        public Move Key { get; private set; }
        /// <summary> Of the tries that fail, how many defences the best one has </summary>
        public int FewestRefuters { get; private set; }
        /// <summary> There is a mate in fewer moves </summary>
        public bool Short { get; private set; }

        public RootSearch(MateSolver solver) => this.solver = solver;

        public void Begin(Position p, int moveCount)
        {
            position = p; n = moveCount; next = 0; reply = -1; KeyCount = 0; Key = Move.None; FewestRefuters = 99; Short = false; killer = Move.None;
            p.GenerateMoves(moves);
        }

        /// <summary> Looks a little further: one defence of one first move. True when there is nothing left to learn </summary>
        public bool Step()
        {
            if (reply < 0)
            {
                if (!NextMove()) return true;
                if (n >= 2 && solver.Holds(position, n - 2)) { Short = true; position.UnmakeMove(); return true; }
                if (n == 1)
                {
                    if (solver.Holds(position, 0)) Keep(); else FewestRefuters = Math.Min(FewestRefuters, 5);
                    return Finish();
                }
                solver.Legal(position, replies);
                if (replies.Count == 0) { if (position.InCheck()) Keep(); return Finish(); }
                int k = replies.IndexOf(killer); if (k > 0) { var t = replies[0]; replies[0] = replies[k]; replies[k] = t; }
                reply = 0; count = 0; cap = KeyCount > 0 ? 1 : Math.Min(FewestRefuters, 5);
            }
            var r = replies[reply++];
            position.MakeMove(r); solver.Nodes++;
            if (!solver.Mates(position, n - 1)) { count++; killer = r; }
            position.UnmakeMove();
            if (count < cap && reply < replies.Count) return false;
            if (count == 0) Keep(); else if (count < cap && KeyCount == 0) FewestRefuters = count;
            return Finish();
        }

        bool NextMove()
        {
            while (next < moves.Count)
            {
                current = moves[next++];
                position.MakeMove(current); solver.Nodes++;
                if (!position.LeftKingInCheck()) return true;
                position.UnmakeMove();
            }
            return false;
        }

        void Keep() { KeyCount++; Key = current; }

        bool Finish()
        {
            position.UnmakeMove(); reply = -1;
            return KeyCount > 3 || next >= moves.Count;
        }

        public void Run() { while (!Step()) { } }

        public bool Sound => !Short && KeyCount == 1;
    }
}

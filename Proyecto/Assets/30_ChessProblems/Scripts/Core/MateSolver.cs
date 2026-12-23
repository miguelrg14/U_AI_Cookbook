// Miguel Rodríguez Gallego
using System.Collections.Generic;
using AICookbook.Chess;

namespace AICookbook.ChessProblems
{
    /// <summary> One move of a solution and what can follow it </summary>
    public sealed class Line { public Move Move; public string San; public int Left; public readonly List<Line> Next = new List<Line>(); }

    /// <summary>
    ///     Exact answer to "can White force mate in n?", with no evaluation at all: the attacker needs one move that works,
    ///     the defender is mated only if every reply loses. The pruning is only the safe kind: stop at the first answer
    ///     and try first the defence that worked last time. (A table of solved positions never hits this shallow.)
    /// </summary>
    public sealed class MateSolver
    {
        const int Depths = 8;
        /// <summary> Moves made since the start: what a search costs </summary>
        public long Nodes;

        readonly List<Move>[] lists = new List<Move>[32];
        readonly Move[] killers = new Move[Depths];
        int ply;

        public MateSolver() { for (int i = 0; i < lists.Length; i++) lists[i] = new List<Move>(256); }

        /// <summary> Forgets which defences worked, so that the same work costs the same again </summary>
        public void Clear() { for (int i = 0; i < Depths; i++) killers[i] = Move.None; }

        List<Move> Generate(Position p) { var list = lists[ply++]; p.GenerateMoves(list); return list; }

        /// <summary> Makes the move; false (and undone) if it leaves the own king in check </summary>
        bool Try(Position p, Move m) { p.MakeMove(m); Nodes++; if (!p.LeftKingInCheck()) return true; p.UnmakeMove(); return false; }

        public bool HasReply(Position p)
        {
            var moves = Generate(p); bool any = false;
            foreach (var m in moves) if (Try(p, m)) { p.UnmakeMove(); any = true; break; }
            ply--; return any;
        }

        bool MateInOne(Position p)
        {
            var moves = Generate(p); bool mate = false;
            foreach (var m in moves)
            {
                if (!Try(p, m)) continue;
                mate = p.InCheck() && !HasReply(p); p.UnmakeMove();
                if (mate) break;
            }
            ply--; return mate;
        }

        /// <summary> The side to move forces mate in n moves or fewer </summary>
        public bool Mates(Position p, int n)
        {
            if (n <= 0) return false;
            if (n == 1) return MateInOne(p);
            bool result = MateInOne(p);
            if (!result)
            {
                var moves = Generate(p);
                foreach (var m in moves)
                {
                    if (!Try(p, m)) continue;
                    result = Holds(p, n - 1); p.UnmakeMove();
                    if (result) break;
                }
                ply--;
            }
            return result;
        }

        /// <summary> Defender to move: it is mated in n more attacker moves or fewer whatever it plays </summary>
        public bool Holds(Position p, int n)
        {
            if (n <= 0) return p.InCheck() && !HasReply(p);
            var moves = Generate(p);
            int k = moves.IndexOf(killers[n]); if (k > 0) { var t = moves[0]; moves[0] = moves[k]; moves[k] = t; }
            bool any = false, holds = true;
            foreach (var r in moves)
            {
                if (!Try(p, r)) continue;
                any = true; bool mated = Mates(p, n); p.UnmakeMove();
                if (!mated) { killers[n] = r; holds = false; break; }
            }
            ply--; return holds && (any || p.InCheck());
        }

        /// <summary>
        ///     Defender to move: how many of its replies escape mate in n, counting up to <paramref name="cap"/>.
        ///     0 means it is mated; 99 means stalemate.
        /// </summary>
        public int Refuters(Position p, int n, int cap)
        {
            var moves = Generate(p); bool any = false; int count = 0;
            foreach (var r in moves)
            {
                if (!Try(p, r)) continue;
                any = true; if (!Mates(p, n)) count++; p.UnmakeMove();
                if (count >= cap) break;
            }
            ply--; return any || p.InCheck() ? count : 99;
        }

        /// <summary> Moves to mate (side to move attacks), 0 if there is no mate within max </summary>
        public int Distance(Position p, int max) { for (int i = 1; i <= max; i++) if (Mates(p, i)) return i; return 0; }

        /// <summary> Every move that mates in n </summary>
        public void Keys(Position p, int n, List<Move> into, int limit = 99)
        {
            into.Clear();
            var moves = Generate(p);
            foreach (var m in moves)
            {
                if (!Try(p, m)) continue;
                if (Holds(p, n - 1)) into.Add(m);
                p.UnmakeMove();
                if (into.Count >= limit) break;
            }
            ply--;
        }

        public void Legal(Position p, List<Move> into)
        {
            into.Clear();
            var moves = Generate(p);
            foreach (var m in moves) if (Try(p, m)) { p.UnmakeMove(); into.Add(m); }
            ply--;
        }

        /// <summary> Defender to move: a reply after which there is no mate in n, or None </summary>
        public Move Refutation(Position p, int n)
        {
            var replies = new List<Move>(); Legal(p, replies);
            foreach (var r in replies) { p.MakeMove(r); bool mated = Mates(p, n); p.UnmakeMove(); if (!mated) return r; }
            return Move.None;
        }

        /// <summary> Defender to move: the reply that lasts longest, and among those the one White answers in fewest ways </summary>
        public Move LongestDefence(Position p, int n)
        {
            var replies = new List<Move>(); var answers = new List<Move>(); Legal(p, replies);
            Move best = Move.None; int most = -1, fewest = int.MaxValue;
            foreach (var r in replies)
            {
                p.MakeMove(r);
                int d = Distance(p, n), ways = int.MaxValue;
                if (d == 0) d = n + 1; else { Keys(p, d, answers); ways = answers.Count; }
                p.UnmakeMove();
                if (d > most || d == most && ways < fewest) { most = d; fewest = ways; best = r; }
            }
            return best;
        }

        /// <summary> The solution as a tree: the key, every defence, and White's quickest answer to each (allocates: for the screen) </summary>
        public Line Tree(Position p, int n)
        {
            var found = new List<Move>(); int d = Distance(p, n); if (d == 0) return null;
            Keys(p, d, found, 1);
            return Branch(p, found[0], d);
        }

        Line Branch(Position p, Move key, int n)
        {
            var line = new Line { Move = key, San = p.ToSan(key), Left = n };
            p.MakeMove(key);
            var replies = new List<Move>(); Legal(p, replies);
            foreach (var r in replies)
            {
                var reply = new Line { Move = r, San = p.ToSan(r), Left = n - 1 };
                p.MakeMove(r); var next = Tree(p, n - 1); p.UnmakeMove();
                if (next != null) reply.Next.Add(next);
                line.Next.Add(reply);
            }
            p.UnmakeMove();
            return line;
        }
    }
}

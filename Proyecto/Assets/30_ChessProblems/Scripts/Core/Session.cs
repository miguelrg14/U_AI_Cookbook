// Miguel Rodríguez Gallego
using System.Collections.Generic;
using AICookbook.Chess;

namespace AICookbook.ChessProblems
{
    public enum Answer { Illegal, Key, Good, Wrong, Mate }

    /// <summary> Somebody solving a problem: is the move good enough, and what does Black answer </summary>
    public sealed class Session
    {
        readonly MateSolver solver;
        public readonly Problem Problem;
        public readonly Position Position;
        readonly List<Move> legal = new List<Move>(), found = new List<Move>();

        /// <summary> White moves left to mate </summary>
        public int Left { get; private set; }
        /// <summary> Black's answer to the last move, waiting for <see cref="Respond"/> </summary>
        public Move Reply { get; private set; }
        public bool Refuted { get; private set; }
        public bool Solved { get; private set; }
        /// <summary> How many defences the wrong move allows </summary>
        public int Defences { get; private set; }
        public bool Waiting => !Reply.IsNone;

        public Session(Problem problem, MateSolver solver)
        {
            Problem = problem; this.solver = solver; Position = new Position(problem.Fen); Left = problem.Moves;
        }

        public void Moves(List<Move> into) => solver.Legal(Position, into);

        public Answer Play(Move move)
        {
            if (Refuted || Solved || Waiting || Position.SideToMove != Piece.White) return Answer.Illegal;
            solver.Legal(Position, legal);
            int i = legal.IndexOf(move); if (i < 0) return Answer.Illegal;
            solver.Clear(); Position.MakeMove(legal[i]); Left--;
            if (solver.Holds(Position, 0)) { Solved = true; return Answer.Mate; }
            if (Left > 0 && solver.Holds(Position, Left))
            {
                Reply = solver.LongestDefence(Position, Left);
                return Left == Problem.Moves - 1 ? Answer.Key : Answer.Good;
            }
            Refuted = true;
            Reply = solver.Refutation(Position, Left);
            Defences = Left > 0 && !Reply.IsNone ? solver.Refuters(Position, Left, 99) : 0;
            return Answer.Wrong;
        }

        /// <summary> Black plays its answer </summary>
        public Move Respond()
        {
            var reply = Reply;
            if (!reply.IsNone) Position.MakeMove(reply);
            Reply = Move.None;
            return reply;
        }

        /// <summary> Takes back White's last move and what followed </summary>
        public void Back()
        {
            if (Position.Ply == 0) return;
            if (Position.SideToMove == Piece.White && Position.Ply % 2 == 0) Position.UnmakeMove();
            Position.UnmakeMove();
            Reply = Move.None; Refuted = Solved = false; Left = Problem.Moves - (Position.Ply + 1) / 2;
        }

        public void Restart() { while (Position.Ply > 0) Back(); }

        /// <summary> A move that mates in time from here, or None </summary>
        public Move Hint()
        {
            if (Position.SideToMove != Piece.White || Left <= 0) return Move.None;
            solver.Clear(); int d = solver.Distance(Position, Left); if (d == 0) return Move.None;
            solver.Keys(Position, d, found, 1); return found[0];
        }

        /// <summary> What White would do next if Black could pass: the threat behind the last move </summary>
        public Move Threat(int left)
        {
            if (Position.SideToMove != Piece.Black || Position.InCheck() || left <= 0) return Move.None;
            Position.MakeNullMove(); solver.Clear();
            int d = solver.Distance(Position, left); Move m = Move.None;
            if (d > 0) { solver.Keys(Position, d, found, 1); m = found[0]; }
            Position.UnmakeNullMove();
            return m;
        }
    }
}

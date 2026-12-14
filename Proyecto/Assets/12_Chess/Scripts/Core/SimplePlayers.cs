// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace AICookbook.Chess
{
    /// <summary>
    ///     A player simpler than <see cref="ChessEngine"/>, to measure it against: each one adds one idea to the one before.
    ///     Scores are from the point of view of the side to move, in centipawns, like the engine's.
    /// </summary>
    public abstract class SimplePlayer
    {
        public abstract string Name { get; }
        /// <summary> Plies looked ahead: 0 for random, 1 for greedy </summary>
        public abstract int Depth { get; }
        /// <summary> Whether <see cref="Score"/> means anything (random play has no opinion) </summary>
        public virtual bool HasScore => true;

        // Statistics of the last decision
        public long Nodes { get; protected set; }
        public int Score { get; protected set; }
        public double Milliseconds { get; private set; }
        /// <summary> How many moves shared the best score (the choice among them is random) </summary>
        public int Ties { get; private set; }

        protected readonly Random Rng;
        protected volatile bool StopRequested;
        protected bool Aborted;

        protected SimplePlayer(int seed) => Rng = new Random(seed);

        /// <summary> Asks a running decision to finish as soon as possible (it then plays its best move so far) </summary>
        public void Stop() => StopRequested = true;

        /// <summary> Move for the side to move. The position is copied: the original is not changed </summary>
        public Move Choose(Position original)
        {
            Position position = original.Clone();
            StopRequested = Aborted = false;
            Nodes = 0;
            Score = 0;
            Ties = 0;
            var timer = Stopwatch.StartNew();

            List<Move> legal = position.LegalMoves();
            Move chosen = Move.None;
            if (legal.Count > 0)
            {
                var best = new List<Move>();
                int bestScore = int.MinValue;
                foreach (Move move in legal)
                {
                    int score = Rate(position, move);
                    if (Aborted) break;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best.Clear();
                    }
                    if (score == bestScore) best.Add(move);
                }
                chosen = best.Count > 0 ? best[Rng.Next(best.Count)] : legal[Rng.Next(legal.Count)];
                Score = bestScore == int.MinValue ? 0 : bestScore;
                Ties = best.Count;
            }
            Milliseconds = timer.Elapsed.TotalMilliseconds;
            return chosen;
        }

        /// <summary> How good <paramref name="move"/> is for the side to move (higher is better) </summary>
        protected abstract int Rate(Position position, Move move);

        /// <summary> Score of a position where the side to move has no legal moves: mated, or a stalemate draw </summary>
        protected static int NoMoves(Position position, int ply) => position.InCheck() ? -(ChessEngine.Mate - ply) : 0;

        protected static bool IsDraw(Position position) =>
            position.HalfmoveClock >= 100 || position.IsRepetition() || position.InsufficientMaterial();
    }

    /// <summary> Any legal move. The floor: anything that thinks at all should beat it almost every game </summary>
    public class RandomPlayer : SimplePlayer
    {
        public RandomPlayer(int seed = 1) : base(seed) { }
        public override string Name => "Random";
        public override int Depth => 0;
        public override bool HasScore => false;

        protected override int Rate(Position position, Move move)
        {
            Nodes++;
            return 0; // every move ties, so the choice is random
        }
    }

    /// <summary>
    ///     Looks one move ahead: plays the move that leaves the best position by the evaluation (material and piece
    ///     squares), mates when it can, and never looks at the answer. It grabs any piece on offer, even one that is
    ///     defended, and walks into one-move threats.
    /// </summary>
    public class GreedyPlayer : SimplePlayer
    {
        public GreedyPlayer(int seed = 1) : base(seed) { }
        public override string Name => "Greedy";
        public override int Depth => 1;

        protected override int Rate(Position position, Move move)
        {
            position.MakeMove(move);
            Nodes++;
            int score;
            if (position.LegalMoves().Count == 0) score = -NoMoves(position, 1);
            else if (IsDraw(position)) score = 0;
            else score = -Evaluation.Evaluate(position);
            position.UnmakeMove();
            return score;
        }
    }

    /// <summary>
    ///     Plain minimax (written as negamax) to a fixed depth, with no pruning and no ordering: it looks at every
    ///     position of the tree, so each extra ply costs about thirty times more. The engine finds the same moves while
    ///     looking at a small part of the tree: that is what alpha-beta, ordering and the table are worth.
    /// </summary>
    public class MinimaxPlayer : SimplePlayer
    {
        /// <summary> Plies to look ahead (read when a decision starts) </summary>
        public int SearchDepth = 3;
        /// <summary> Stop and play the best move so far after this many positions (0: no limit) </summary>
        public long NodeLimit = 0;

        int depth;
        readonly List<Move>[] moveLists = new List<Move>[16];

        public MinimaxPlayer(int seed = 1) : base(seed)
        {
            for (int i = 0; i < moveLists.Length; i++) moveLists[i] = new List<Move>(64);
        }

        public override string Name => "Minimax";
        public override int Depth => depth;

        protected override int Rate(Position position, Move move)
        {
            if (Nodes == 0) depth = Math.Max(1, Math.Min(SearchDepth, moveLists.Length - 1));
            position.MakeMove(move);
            int score = -Value(position, depth - 1, 1);
            position.UnmakeMove();
            return score;
        }

        int Value(Position position, int remaining, int ply)
        {
            Nodes++;
            if (StopRequested || (NodeLimit > 0 && Nodes >= NodeLimit)) Aborted = true;
            if (Aborted) return 0;
            if (IsDraw(position)) return 0;

            List<Move> moves = moveLists[ply];
            position.GenerateMoves(moves);
            int best = int.MinValue;
            for (int i = 0; i < moves.Count; i++)
            {
                Move move = moves[i];
                position.MakeMove(move);
                bool legal = !position.LeftKingInCheck();
                // At the depth limit one legal move is enough: it shows the position is not mate or stalemate
                int score = legal && remaining > 0 ? -Value(position, remaining - 1, ply + 1) : 0;
                position.UnmakeMove();
                if (!legal) continue;
                if (remaining <= 0) return Evaluation.Evaluate(position);
                if (Aborted) return 0;
                if (score > best) best = score;
            }
            return best == int.MinValue ? NoMoves(position, ply) : best;
        }
    }
}

// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace AICookbook.Chess
{
    /// <summary> One completed iteration of the iterative deepening loop </summary>
    public struct ChessIteration
    {
        public int Depth;
        public Move Move;
        public int Score;
        public long Nodes;
        public double Milliseconds;
    }

    public struct ChessSearchResult
    {
        public Move Move;
        public int Score;
        public long Nodes;
    }

    /// <summary>
    ///     A chess engine: Negamax with alpha-beta pruning, plus the techniques that make it play in real time.
    ///     Each one can be switched off to see what it is worth.
    ///     <list type="bullet">
    ///         <item>iterative deepening: search depth 1, 2, 3... until the time per move runs out, and play the move of
    ///               the deepest search that finished</item>
    ///         <item>transposition table: positions reached by different move orders are searched once</item>
    ///         <item>move ordering: the best move remembered for the position, then captures of valuable pieces with
    ///               cheap ones, then quiet moves that caused cut-offs elsewhere (killer and history moves)</item>
    ///         <item>quiescence search: at the depth limit, keep searching captures until the position is calm, so the
    ///               engine doesn't stop in the middle of an exchange and misjudge it</item>
    ///         <item>opening book: well-known opening lines are played without searching</item>
    ///     </list>
    ///     The search runs on its own copy of the position, so it can run on a background thread.
    /// </summary>
    public class ChessEngine
    {
        public int TimeBudgetMs = 1000;
        public int MaxDepth = 64;
        public bool UseTable = true;
        public bool UseOrdering = true;
        public bool UseQuiescence = true;
        public bool UseBook = true;

        public const int Mate = 100_000;
        const int MateThreshold = Mate - 1000;
        const int Infinity = Mate + 1;
        const int MaxPly = 128;

        // Statistics of the last search (read them when the search is over)
        public readonly List<ChessIteration> Iterations = new List<ChessIteration>();
        public readonly List<Move> PrincipalVariation = new List<Move>();
        public long Nodes { get; private set; }
        public long QuiescenceNodes { get; private set; }
        public long TableHits { get; private set; }
        public long CutOffs { get; private set; }
        public long FirstMoveCutOffs { get; private set; }
        public bool FromBook { get; private set; }
        public bool TimedOut { get; private set; }
        public bool Solved { get; private set; }
        public double Milliseconds { get; private set; }
        public int ReachedDepth => Iterations.Count > 0 ? Iterations[Iterations.Count - 1].Depth : 0;
        public double FirstMoveCutOffRate => CutOffs > 0 ? (double)FirstMoveCutOffs / CutOffs : 0.0;
        /// <summary> Depth being searched right now (safe to read from another thread while searching) </summary>
        public volatile int CurrentDepth;

        volatile bool stopRequested;
        bool aborted;
        Stopwatch timer;
        Position position;
        readonly Random random;

        // ---------------------------------------------------------------- transposition table

        const int TableBits = 18;
        const byte Exact = 0, Lower = 1, Upper = 2;

        struct Entry
        {
            public ulong Key;
            public Move Move;
            public int Score;
            public short Depth;
            public byte Flag;
        }

        readonly Entry[] table = new Entry[1 << TableBits];

        // ---------------------------------------------------------------- move ordering

        readonly List<Move>[] moveLists = new List<Move>[MaxPly + 1];
        readonly int[][] moveScores = new int[MaxPly + 1][];
        readonly Move[,] killers = new Move[MaxPly + 1, 2];
        readonly int[] history = new int[2 * 64 * 64];

        public ChessEngine(int seed = 1)
        {
            random = new Random(seed);
            for (int i = 0; i <= MaxPly; i++)
            {
                moveLists[i] = new List<Move>(64);
                moveScores[i] = new int[256];
            }
        }

        /// <summary> Forgets the transposition table (new game) </summary>
        public void Clear() => Array.Clear(table, 0, table.Length);

        /// <summary> Asks a running search to finish as soon as possible (its result is then the last finished depth) </summary>
        public void Stop() => stopRequested = true;

        // ---------------------------------------------------------------- search

        /// <summary> Best move for the side to move. The position is copied: the original is not changed </summary>
        public ChessSearchResult Search(Position original)
        {
            position = original.Clone();
            Iterations.Clear();
            PrincipalVariation.Clear();
            Nodes = QuiescenceNodes = TableHits = CutOffs = FirstMoveCutOffs = 0;
            FromBook = TimedOut = Solved = aborted = stopRequested = false;
            CurrentDepth = 0;
            timer = Stopwatch.StartNew();

            var best = new ChessSearchResult { Move = Move.None };
            if (UseBook && OpeningBook.TryGetMove(position, random, out Move bookMove))
            {
                FromBook = true;
                best.Move = bookMove;
                Milliseconds = timer.Elapsed.TotalMilliseconds;
                return best;
            }

            Array.Clear(killers, 0, killers.Length);
            for (int i = 0; i < history.Length; i++) history[i] /= 8; // older searches count less

            List<Move> rootMoves = position.LegalMoves();
            if (rootMoves.Count == 0) return best;
            best.Move = rootMoves[0];

            for (int depth = 1; depth <= MaxDepth; depth++)
            {
                CurrentDepth = depth;
                long before = Nodes;
                ChessSearchResult result = Root(rootMoves, depth, best.Move);
                if (aborted)
                {
                    TimedOut = true;
                    break;
                }

                best = result;
                Iterations.Add(new ChessIteration
                {
                    Depth = depth, Move = result.Move, Score = result.Score,
                    Nodes = Nodes - before, Milliseconds = timer.Elapsed.TotalMilliseconds,
                });

                if (Math.Abs(result.Score) >= MateThreshold) { Solved = true; break; }
                if (rootMoves.Count == 1) break; // only one legal move: nothing to think about
                // the next depth costs several times this one: don't start what can't finish
                if (timer.ElapsedMilliseconds * 2.5 >= TimeBudgetMs) break;
            }

            best.Nodes = Nodes;
            Milliseconds = timer.Elapsed.TotalMilliseconds;
            ExtractPrincipalVariation(best.Move);
            return best;
        }

        ChessSearchResult Root(List<Move> moves, int depth, Move previousBest)
        {
            // The previous iteration's best move first: it is the most likely to stay the best
            if (UseOrdering)
            {
                int index = moves.IndexOf(previousBest);
                if (index > 0)
                {
                    moves.RemoveAt(index);
                    moves.Insert(0, previousBest);
                }
            }

            var result = new ChessSearchResult { Move = moves[0], Score = -Infinity };
            int alpha = -Infinity, beta = Infinity;
            Nodes++;

            foreach (Move move in moves)
            {
                position.MakeMove(move);
                int score = -Value(depth - 1, 1, -beta, -alpha);
                position.UnmakeMove();
                if (aborted) return result;

                if (score > result.Score)
                {
                    result.Score = score;
                    result.Move = move;
                }
                if (score > alpha) alpha = score;
            }
            Store(depth, result.Score, Exact, result.Move, 0);
            return result;
        }

        int Value(int depth, int ply, int alpha, int beta)
        {
            if ((++Nodes & 2047) == 0 && (stopRequested || timer.ElapsedMilliseconds >= TimeBudgetMs)) aborted = true;
            if (aborted) return 0;

            if (position.HalfmoveClock >= 100 || position.IsRepetition() || position.InsufficientMaterial()) return 0;
            if (ply >= MaxPly) return Evaluation.Evaluate(position);

            bool inCheck = position.InCheck();
            if (inCheck) depth++; // a check must be answered: look one move further
            if (depth <= 0) return UseQuiescence ? Quiescence(ply, alpha, beta) : Evaluation.Evaluate(position);

            // Mate distance: a mate found closer to the root can't be improved here
            alpha = Math.Max(alpha, -(Mate - ply));
            beta = Math.Min(beta, Mate - ply - 1);
            if (alpha >= beta) return alpha;

            int alphaStart = alpha;
            Move tableMove = Move.None;
            if (UseTable)
            {
                ref Entry entry = ref table[(int)(position.Hash & ((1UL << TableBits) - 1))];
                if (entry.Key == position.Hash)
                {
                    tableMove = entry.Move;
                    if (entry.Depth >= depth)
                    {
                        int stored = FromTable(entry.Score, ply);
                        if (entry.Flag == Exact || (entry.Flag == Lower && stored >= beta) || (entry.Flag == Upper && stored <= alpha))
                        {
                            TableHits++;
                            return stored;
                        }
                    }
                }
            }

            List<Move> moves = moveLists[ply];
            position.GenerateMoves(moves);
            int[] scores = moveScores[ply];
            if (UseOrdering) ScoreMoves(moves, scores, tableMove, ply);

            int best = -Infinity, legal = 0;
            Move bestMove = Move.None;
            for (int i = 0; i < moves.Count; i++)
            {
                if (UseOrdering) PickNext(moves, scores, i);
                Move move = moves[i];
                position.MakeMove(move);
                if (position.LeftKingInCheck())
                {
                    position.UnmakeMove();
                    continue;
                }
                legal++;
                int score = -Value(depth - 1, ply + 1, -beta, -alpha);
                position.UnmakeMove();
                if (aborted) return 0;

                if (score > best)
                {
                    best = score;
                    bestMove = move;
                }
                if (score > alpha) alpha = score;
                if (alpha >= beta)
                {
                    CutOffs++;
                    if (legal == 1) FirstMoveCutOffs++;
                    if (IsQuiet(move)) RememberCutOff(move, ply, depth);
                    break;
                }
            }

            if (legal == 0) return inCheck ? -(Mate - ply) : 0; // checkmate or stalemate

            byte flag = best <= alphaStart ? Upper : best >= beta ? Lower : Exact;
            Store(depth, best, flag, bestMove, ply);
            return best;
        }

        /// <summary> Only captures until the position is calm. The side to move may also "stand pat" and not capture </summary>
        int Quiescence(int ply, int alpha, int beta)
        {
            if ((++Nodes & 2047) == 0 && (stopRequested || timer.ElapsedMilliseconds >= TimeBudgetMs)) aborted = true;
            if (aborted) return 0;
            QuiescenceNodes++;

            int standPat = Evaluation.Evaluate(position);
            if (standPat >= beta || ply >= MaxPly) return standPat;
            if (standPat > alpha) alpha = standPat;

            List<Move> moves = moveLists[ply];
            position.GenerateMoves(moves, capturesOnly: true);
            int[] scores = moveScores[ply];
            if (UseOrdering) ScoreMoves(moves, scores, Move.None, ply);

            for (int i = 0; i < moves.Count; i++)
            {
                if (UseOrdering) PickNext(moves, scores, i);
                Move move = moves[i];
                position.MakeMove(move);
                if (position.LeftKingInCheck())
                {
                    position.UnmakeMove();
                    continue;
                }
                int score = -Quiescence(ply + 1, -beta, -alpha);
                position.UnmakeMove();
                if (aborted) return 0;

                if (score >= beta) return score;
                if (score > alpha) alpha = score;
            }
            return alpha;
        }

        // ---------------------------------------------------------------- move ordering

        void ScoreMoves(List<Move> moves, int[] scores, Move tableMove, int ply)
        {
            int side = position.SideToMove == Piece.White ? 0 : 1;
            for (int i = 0; i < moves.Count; i++)
            {
                Move move = moves[i];
                int victim = move.Flag == Move.EnPassant ? Piece.Pawn : Piece.Type(position.Board[move.To]);
                int attacker = Piece.Type(position.Board[move.From]);

                if (move == tableMove) scores[i] = 10_000_000;
                else if (victim != 0) scores[i] = 1_000_000 + Evaluation.Value[victim] * 10 - Evaluation.Value[attacker] / 10; // most valuable victim, least valuable attacker
                else if (move.Promotion == Piece.Queen) scores[i] = 900_000;
                else if (move == killers[ply, 0]) scores[i] = 800_000;
                else if (move == killers[ply, 1]) scores[i] = 790_000;
                else scores[i] = Math.Min(history[side * 4096 + move.From * 64 + move.To], 700_000);
            }
        }

        /// <summary> Selection sort one step at a time: after a cut-off the rest never needs sorting </summary>
        static void PickNext(List<Move> moves, int[] scores, int index)
        {
            int best = index;
            for (int j = index + 1; j < moves.Count; j++)
                if (scores[j] > scores[best]) best = j;
            if (best == index) return;
            (moves[index], moves[best]) = (moves[best], moves[index]);
            (scores[index], scores[best]) = (scores[best], scores[index]);
        }

        bool IsQuiet(Move move) => position.Board[move.To] == 0 && move.Flag != Move.EnPassant && move.Promotion == 0;

        void RememberCutOff(Move move, int ply, int depth)
        {
            if (!UseOrdering) return;
            if (killers[ply, 0] != move)
            {
                killers[ply, 1] = killers[ply, 0];
                killers[ply, 0] = move;
            }
            // the move was unmade: the side that played it is the side to move again
            int side = position.SideToMove == Piece.White ? 0 : 1;
            history[side * 4096 + move.From * 64 + move.To] += depth * depth;
        }

        // ---------------------------------------------------------------- transposition table

        void Store(int depth, int score, byte flag, Move move, int ply)
        {
            if (!UseTable) return;
            ref Entry entry = ref table[(int)(position.Hash & ((1UL << TableBits) - 1))];
            bool samePosition = entry.Key == position.Hash;
            if (samePosition && entry.Depth > depth) return;
            // keep the remembered move of this position if this search found none
            if (!move.IsNone || !samePosition) entry.Move = move;
            entry.Key = position.Hash;
            entry.Depth = (short)depth;
            entry.Score = ToTable(score, ply);
            entry.Flag = flag;
        }

        // Mate scores depend on the distance from the root; the table stores them as distance from the position
        static int ToTable(int score, int ply) => score >= MateThreshold ? score + ply : score <= -MateThreshold ? score - ply : score;
        static int FromTable(int score, int ply) => score >= MateThreshold ? score - ply : score <= -MateThreshold ? score + ply : score;

        /// <summary> The line the engine expects: its move, the best answer, and so on, read back from the table </summary>
        void ExtractPrincipalVariation(Move first)
        {
            PrincipalVariation.Clear();
            if (first.IsNone) return;
            PrincipalVariation.Add(first);
            position.MakeMove(first);
            int made = 1;
            var seen = new HashSet<ulong> { position.Hash };
            while (UseTable && made < 12)
            {
                ref Entry entry = ref table[(int)(position.Hash & ((1UL << TableBits) - 1))];
                if (entry.Key != position.Hash || entry.Move.IsNone) break;
                Move move = entry.Move;
                if (!position.LegalMoves().Contains(move)) break;
                PrincipalVariation.Add(move);
                position.MakeMove(move);
                made++;
                if (!seen.Add(position.Hash)) break;
            }
            for (int i = 0; i < made; i++) position.UnmakeMove();
        }

        /// <summary> "+1.25" in pawns, or "Mate in 3" / "Mated in 2" (moves of the side to move) </summary>
        public static string ScoreText(int score)
        {
            if (Math.Abs(score) >= MateThreshold)
            {
                int plies = Mate - Math.Abs(score);
                int moves = (plies + 1) / 2;
                return score > 0 ? $"Mate in {moves}" : $"Mated in {moves}";
            }
            return (score >= 0 ? "+" : "") + (score / 100.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        }

        public static bool IsMateScore(int score) => Math.Abs(score) >= MateThreshold;
    }
}

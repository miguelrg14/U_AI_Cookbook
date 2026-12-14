// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace AICookbook.Minimax
{
    /// <summary> One completed iteration of the iterative deepening loop </summary>
    public struct Iteration
    {
        public int Depth;
        public int Column;
        public int Score;
        public long Nodes;
        public double Milliseconds;
    }

    /// <summary>
    ///     The Negamax α-β search of <see cref="AdversarialSearch"/>, made into an engine with the usual techniques
    ///     of game engines, each of which can be switched off to see what it is worth:
    ///     <list type="bullet">
    ///         <item>iterative deepening: search depth 1, 2, 3... until the time budget runs out, and play the move of
    ///               the deepest search that finished. The time is fixed instead of the depth</item>
    ///         <item>transposition table: positions reached by different move orders are searched once. Each position
    ///               has a Zobrist hash (a random number per cell and colour, XOR-ed together), updated move by move</item>
    ///         <item>move ordering: the best move remembered for the position first, then moves that caused cut-offs at
    ///               the same ply elsewhere (killer moves), then by history score. The better the first move, the
    ///               more alpha-beta prunes; the shallow iterations make the deep one well ordered</item>
    ///         <item>opening book: the first moves come from <see cref="OpeningBook"/> without searching</item>
    ///     </list>
    ///     The table survives between moves of the same game, as in a real engine; call <see cref="Clear"/> for a new game.
    /// </summary>
    public class SearchEngine
    {
        public int TimeBudgetMs = 300;
        public int MaxDepth = 42;
        public bool UseTable = true;
        public bool UseOrdering = true;
        public bool UseBook = true;

        // Statistics of the last search
        public readonly List<Iteration> Iterations = new List<Iteration>();
        public long Nodes { get; private set; }
        public long TableHits { get; private set; }
        public long CutOffs { get; private set; }
        /// <summary> Cut-offs produced by the first move tried: the share shows how good the ordering is </summary>
        public long FirstMoveCutOffs { get; private set; }
        public bool FromBook { get; private set; }
        public bool TimedOut { get; private set; }
        /// <summary> The search saw a forced result: the score is a win or a loss in a known number of moves </summary>
        public bool Solved { get; private set; }
        public int ReachedDepth => Iterations.Count > 0 ? Iterations[Iterations.Count - 1].Depth : 0;
        public double FirstMoveCutOffRate => CutOffs > 0 ? (double)FirstMoveCutOffs / CutOffs : 0.0;

        const int Infinity = BoardEvaluator.WinScore * 2;
        const int MateThreshold = BoardEvaluator.WinScore - 1000;
        const int TableBits = 18;
        const byte Exact = 0, Lower = 1, Upper = 2;

        struct Entry
        {
            public ulong Key;
            public int Score;
            public sbyte Depth;
            public byte Flag;
            public sbyte Move;
        }

        readonly Entry[] table = new Entry[1 << TableBits];
        ulong[] keys;
        int keyColumns, keyRows;
        readonly Random keyRandom = new Random(20261214);

        int[,] killers; // [ply, slot]
        int[] history;  // [player * columns + column]
        Stopwatch timer;
        bool aborted;
        int columns, rows;

        /// <summary> Forgets the table and the ordering statistics (new game) </summary>
        public void Clear()
        {
            Array.Clear(table, 0, table.Length);
            history = null;
        }

        /// <summary> Best column for <paramref name="player"/>. Works on a copy: the board is not changed </summary>
        public SearchResult Search(int[,] original, int player)
        {
            var board = (int[,])original.Clone();
            columns = ConnectFourRules.Columns(board);
            rows = ConnectFourRules.Rows(board);
            PrepareKeys();
            Iterations.Clear();
            Nodes = TableHits = CutOffs = FirstMoveCutOffs = 0;
            FromBook = TimedOut = Solved = aborted = false;

            if (UseBook && OpeningBook.TryGetMove(board, out int bookMove))
            {
                FromBook = true;
                return new SearchResult { Column = bookMove };
            }

            if (history == null || history.Length != 3 * columns) history = new int[3 * columns];
            int empty = 0;
            for (int c = 0; c < columns; c++)
            for (int r = 0; r < rows; r++)
                if (board[c, r] == ConnectFourRules.Empty) empty++;
            killers = new int[empty + 2, 2];
            for (int i = 0; i < killers.GetLength(0); i++) killers[i, 0] = killers[i, 1] = -1;

            ulong hash = Hash(board);
            timer = Stopwatch.StartNew();
            var best = new SearchResult { Column = -1 };

            for (int depth = 1; depth <= Math.Min(MaxDepth, empty); depth++)
            {
                long before = Nodes;
                SearchResult result = Root(board, depth, player, hash);
                if (aborted)
                {
                    TimedOut = true;
                    break;
                }

                best = result;
                Iterations.Add(new Iteration
                {
                    Depth = depth, Column = result.Column, Score = result.Score,
                    Nodes = Nodes - before, Milliseconds = timer.Elapsed.TotalMilliseconds,
                });

                // A forced win or loss found: searching deeper can't change it
                if (Math.Abs(result.Score) >= MateThreshold)
                {
                    Solved = true;
                    break;
                }
                if (timer.ElapsedMilliseconds >= TimeBudgetMs) break;
            }

            // Not even depth 1 finished (tiny budget): any legal move
            if (best.Column < 0) best.Column = ConnectFourRules.OrderedMoves(board)[0];
            best.Nodes = Nodes;
            return best;
        }

        SearchResult Root(int[,] board, int depth, int player, ulong hash)
        {
            var result = new SearchResult { Column = -1, Score = -Infinity };
            int alpha = -Infinity, beta = Infinity;
            int opponent = ConnectFourRules.Opponent(player);
            Nodes++;

            foreach (int column in Ordered(board, player, 0, hash))
            {
                int row = ConnectFourRules.Drop(board, column, player);
                int score = -Value(board, depth - 1, 1, -beta, -alpha, opponent, hash ^ Key(column, row, player));
                ConnectFourRules.Undo(board, column, row);
                if (aborted) return result;

                if (score > result.Score)
                {
                    result.Score = score;
                    result.Column = column;
                }
                if (score > alpha) alpha = score;
            }
            Store(hash, depth, result.Score, Exact, result.Column, 0);
            return result;
        }

        int Value(int[,] board, int depth, int ply, int alpha, int beta, int toMove, ulong hash)
        {
            Nodes++;
            if ((Nodes & 1023) == 0 && timer.ElapsedMilliseconds >= TimeBudgetMs) aborted = true;
            if (aborted) return 0;

            int justMoved = ConnectFourRules.Opponent(toMove);
            if (ConnectFourRules.IsWin(board, justMoved)) return -(BoardEvaluator.WinScore - ply);
            if (ConnectFourRules.IsFull(board)) return 0;
            if (depth <= 0) return BoardEvaluator.Evaluate(board, toMove);

            int alphaStart = alpha;
            if (UseTable)
            {
                ref Entry entry = ref table[(int)(hash & ((1UL << TableBits) - 1))];
                if (entry.Key == hash && entry.Depth >= depth)
                {
                    int stored = FromTable(entry.Score, ply);
                    if (entry.Flag == Exact) { TableHits++; return stored; }
                    if (entry.Flag == Lower && stored >= beta) { TableHits++; return stored; }
                    if (entry.Flag == Upper && stored <= alpha) { TableHits++; return stored; }
                }
            }

            int best = -Infinity, bestMove = -1, tried = 0;
            foreach (int column in Ordered(board, toMove, ply, hash))
            {
                int row = ConnectFourRules.Drop(board, column, toMove);
                int value = -Value(board, depth - 1, ply + 1, -beta, -alpha, justMoved, hash ^ Key(column, row, toMove));
                ConnectFourRules.Undo(board, column, row);
                if (aborted) return 0;
                tried++;

                if (value > best)
                {
                    best = value;
                    bestMove = column;
                }
                if (best > alpha) alpha = best;
                if (alpha >= beta)
                {
                    CutOffs++;
                    if (tried == 1) FirstMoveCutOffs++;
                    RememberCutOff(column, ply, toMove, depth);
                    break;
                }
            }

            byte flag = best <= alphaStart ? Upper : best >= beta ? Lower : Exact;
            Store(hash, depth, best, flag, bestMove, ply);
            return best;
        }

        // ---------------------------------------------------------------- move ordering

        List<int> Ordered(int[,] board, int toMove, int ply, ulong hash)
        {
            var moves = ConnectFourRules.OrderedMoves(board); // centre first: the baseline
            if (!UseOrdering) return moves;

            int tableMove = -1;
            if (UseTable)
            {
                ref Entry entry = ref table[(int)(hash & ((1UL << TableBits) - 1))];
                if (entry.Key == hash) tableMove = entry.Move;
            }

            // Rank every move once, then a stable insertion sort (a handful of moves): equal ranks keep the
            // centre-first order
            int count = moves.Count;
            var ranks = new int[count];
            for (int i = 0; i < count; i++)
            {
                int column = moves[i];
                ranks[i] = column == tableMove ? int.MaxValue
                    : ply < killers.GetLength(0) && (killers[ply, 0] == column || killers[ply, 1] == column) ? int.MaxValue - 1
                    : history[toMove * columns + column];
            }
            for (int i = 1; i < count; i++)
            {
                int move = moves[i], rank = ranks[i], j = i - 1;
                while (j >= 0 && ranks[j] < rank)
                {
                    moves[j + 1] = moves[j];
                    ranks[j + 1] = ranks[j];
                    j--;
                }
                moves[j + 1] = move;
                ranks[j + 1] = rank;
            }
            return moves;
        }

        void RememberCutOff(int column, int ply, int toMove, int depth)
        {
            if (!UseOrdering) return;
            if (ply < killers.GetLength(0) && killers[ply, 0] != column)
            {
                killers[ply, 1] = killers[ply, 0];
                killers[ply, 0] = column;
            }
            history[toMove * columns + column] += depth * depth;
        }

        // ---------------------------------------------------------------- transposition table

        void Store(ulong hash, int depth, int score, byte flag, int move, int ply)
        {
            if (!UseTable) return;
            ref Entry entry = ref table[(int)(hash & ((1UL << TableBits) - 1))];
            // Replace unless the slot holds a deeper search of the same position
            if (entry.Key == hash && entry.Depth > depth) return;
            entry.Key = hash;
            entry.Depth = (sbyte)Math.Min(depth, sbyte.MaxValue);
            entry.Score = ToTable(score, ply);
            entry.Flag = flag;
            entry.Move = (sbyte)move;
        }

        // Win scores depend on the distance from the root; the table stores them as distance from the position
        static int ToTable(int score, int ply) => score >= MateThreshold ? score + ply : score <= -MateThreshold ? score - ply : score;
        static int FromTable(int score, int ply) => score >= MateThreshold ? score - ply : score <= -MateThreshold ? score + ply : score;

        // ---------------------------------------------------------------- Zobrist hashing

        void PrepareKeys()
        {
            if (keys != null && keyColumns == columns && keyRows == rows) return;
            keyColumns = columns;
            keyRows = rows;
            keys = new ulong[columns * rows * 2];
            var bytes = new byte[8];
            for (int i = 0; i < keys.Length; i++)
            {
                keyRandom.NextBytes(bytes);
                keys[i] = BitConverter.ToUInt64(bytes, 0);
            }
            Clear();
        }

        ulong Key(int column, int row, int player) => keys[((column * rows) + row) * 2 + (player - 1)];

        /// <summary> Hash of a whole board; the search then updates it with one XOR per move </summary>
        public ulong Hash(int[,] board)
        {
            columns = ConnectFourRules.Columns(board);
            rows = ConnectFourRules.Rows(board);
            PrepareKeys();
            ulong hash = 0;
            for (int c = 0; c < columns; c++)
            for (int r = 0; r < rows; r++)
                if (board[c, r] != ConnectFourRules.Empty) hash ^= Key(c, r, board[c, r]);
            return hash;
        }
    }
}

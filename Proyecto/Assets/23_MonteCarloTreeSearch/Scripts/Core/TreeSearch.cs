// Miguel Rodríguez Gallego
using System;

namespace AICookbook.MonteCarloTreeSearch
{
    public enum Method { RandomGames, Uct, Rave }

    /// <summary>
    ///     Monte Carlo tree search. It knows the rules and nothing else about how to play: it finishes the game at random
    ///     thousands of times and grows a tree towards the moves that win more often.
    /// </summary>
    public sealed class TreeSearch
    {
        /// <summary> A move is only opened into its replies once it has been tried this many times </summary>
        const int OpenAfter = 6;

        public readonly Method Method;
        /// <summary> How much it looks at moves that have been tried little </summary>
        public float Curiosity;
        /// <summary> With RAVE, for how many tries the shared clue weighs more than the results of the move itself </summary>
        public float ClueTrust = 700f;

        public HexBoard Board { get; private set; }
        public int Count { get; private set; }
        /// <summary> How many random games ended with each cell in red hands, out of <see cref="OwnedGames"/> </summary>
        public readonly int[] OwnedByRed;
        public int OwnedGames { get; private set; }
        public int Played { get; private set; }
        public int Deepest { get; private set; }

        // The tree, one array per field. The children of a node are together, and always after it
        readonly int[] first, visits, owner;
        readonly short[] count, move;
        readonly float[] wins, clueVisits, clueWins;

        readonly Side[] stones;
        readonly int[] empty, path;
        uint random;

        public TreeSearch(HexBoard board, Method method, int seed, int capacity = 700000)
        {
            Board = board; Method = method;
            Curiosity = method == Method.Rave ? 0.1f : 0.4f;
            first = new int[capacity]; visits = new int[capacity]; owner = new int[capacity];
            count = new short[capacity]; move = new short[capacity];
            wins = new float[capacity]; clueVisits = new float[capacity]; clueWins = new float[capacity];
            for (int i = 0; i < capacity; i++) owner[i] = -1;
            stones = new Side[board.Cells]; empty = new int[board.Cells]; path = new int[board.Cells + 1];
            OwnedByRed = new int[board.Cells];
            random = (uint)seed * 2654435761u | 1u;
            Clear();
        }

        public int First(int node) => first[node];
        public int Children(int node) => count[node];
        public int Move(int node) => move[node];
        public int Visits(int node) => visits[node];
        /// <summary> Share of the games won by whoever made the move of this node </summary>
        public float Rate(int node) => visits[node] == 0 ? 0.5f : wins[node] / visits[node];

        /// <summary> Forgets everything and starts from the board as it is now </summary>
        public void Clear()
        {
            Count = 1;
            Reset(0, -1);
            Array.Clear(OwnedByRed, 0, OwnedByRed.Length);
            OwnedGames = Played = Deepest = 0;
        }

        void Reset(int node, int cell)
        {
            first[node] = 0; count[node] = 0; move[node] = (short)cell; visits[node] = 0;
            wins[node] = clueVisits[node] = clueWins[node] = 0f;
        }

        public void Search(int games) { for (int i = 0; i < games; i++) PlayOne(); }

        /// <summary> One round: go down the tree, open a leaf, finish the game at random and tell everybody how it went </summary>
        public void PlayOne()
        {
            Array.Copy(Board.Stones, stones, stones.Length);
            Side turn = Board.Turn;
            int node = 0, depth = 0;
            path[0] = 0;
            while (true)
            {
                if (count[node] == 0 && (node == 0 || Method != Method.RandomGames && visits[node] >= OpenAfter)) Open(node);
                if (count[node] == 0) break;
                node = Choose(node);
                stones[move[node]] = turn;
                turn = HexBoard.Other(turn);
                path[++depth] = node;
            }
            if (depth > Deepest) Deepest = depth;

            Side winner = Finish(turn);
            Learn(depth, winner);
            for (int i = 0; i < stones.Length; i++) if (stones[i] == Side.Red) OwnedByRed[i]++;
            OwnedGames++; Played++;
        }

        void Open(int node)
        {
            int free = 0;
            for (int i = 0; i < stones.Length; i++) if (stones[i] == Side.None) free++;
            if (free == 0 || Count + free > first.Length) return;
            first[node] = Count; count[node] = (short)free;
            for (int i = 0; i < stones.Length; i++) if (stones[i] == Side.None) Reset(Count++, i);
        }

        int Choose(int node)
        {
            int from = first[node], to = from + count[node], best = from;
            float bestScore = float.MinValue;
            if (Method == Method.RandomGames)
            {
                // No tree: the same number of games for each move
                for (int i = from; i < to; i++) if (visits[i] < visits[best]) best = i;
                return best;
            }
            float log = (float)Math.Log(visits[node] + 1f);
            int start = from + Next(to - from); // so that ties do not always go to the first cells
            for (int k = from; k < to; k++)
            {
                int i = start + k - from; if (i >= to) i -= to - from;
                float n = visits[i], score;
                if (Method == Method.Uct) score = n == 0f ? 1000f : wins[i] / n + Curiosity * (float)Math.Sqrt(log / n);
                else
                {
                    float own = n == 0f ? 0.5f : wins[i] / n, clue = clueVisits[i] == 0f ? 0.5f : clueWins[i] / clueVisits[i];
                    float trust = (float)Math.Sqrt(ClueTrust / (3f * n + ClueTrust));
                    score = own + (clue - own) * trust + Curiosity * (float)Math.Sqrt(log / (n + 1f));
                }
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        /// <summary> Deals the empty cells at random between the two sides. The order does not matter to who wins </summary>
        Side Finish(Side turn)
        {
            int free = 0;
            for (int i = 0; i < stones.Length; i++) if (stones[i] == Side.None) empty[free++] = i;
            int mine = (free + 1) / 2;
            Side other = HexBoard.Other(turn);
            for (int i = 0; i < mine; i++)
            {
                int k = i + Next(free - i), cell = empty[k];
                empty[k] = empty[i];
                stones[cell] = turn;
            }
            for (int i = mine; i < free; i++) stones[empty[i]] = other;
            return Board.Joined(stones, Side.Red) ? Side.Red : Side.Blue;
        }

        void Learn(int depth, Side winner)
        {
            Side turn = Board.Turn; // who chooses at the node of each level
            for (int d = 0; d <= depth; d++)
            {
                int node = path[d];
                visits[node]++;
                if (winner != turn) wins[node]++; // the move of the node was made by the other side
                if (Method == Method.Rave)
                {
                    // Every cell this side ended up with counts as if it had been played now
                    float won = winner == turn ? 1f : 0f;
                    for (int i = first[node], to = i + count[node]; i < to; i++)
                        if (stones[move[i]] == turn) { clueVisits[i]++; clueWins[i] += won; }
                }
                turn = HexBoard.Other(turn);
            }
        }

        /// <summary> The node of the best move: the one tried most, since that is where the good results kept leading </summary>
        public int Best(int node = 0)
        {
            int best = -1;
            for (int i = first[node], to = i + count[node]; i < to; i++)
                if (best < 0 || (Method == Method.RandomGames ? Rate(i) > Rate(best) : visits[i] > visits[best])) best = i;
            return best;
        }

        /// <summary>
        ///     Call after a move has been played on the board. The part of the tree under it is kept and moved to the front of
        ///     the arrays; the rest is dropped.
        /// </summary>
        public void Follow(int cell)
        {
            int root = -1;
            for (int i = first[0], to = i + count[0]; i < to; i++) if (move[i] == cell) root = i;
            if (root < 0 || count[root] == 0) { Clear(); return; }

            int old = Count;
            Copy(root, 0);
            owner[first[0]] = 0;
            int next = 1;
            // Families are visited in the order they were made. As parents come first, each one has already been marked
            for (int i = first[0]; i < old;)
            {
                int parent = owner[i];
                if (parent < 0) { i++; continue; }
                owner[i] = -1;
                int n = count[parent];
                first[parent] = next;
                for (int k = 0; k < n; k++)
                {
                    Copy(i + k, next + k);
                    if (count[next + k] > 0) owner[first[next + k]] = next + k;
                }
                next += n; i += n;
            }
            Count = next;
            Array.Clear(OwnedByRed, 0, OwnedByRed.Length);
            OwnedGames = Deepest = 0;
            Played = visits[0];
        }

        void Copy(int from, int to)
        {
            first[to] = first[from]; count[to] = count[from]; move[to] = move[from]; visits[to] = visits[from];
            wins[to] = wins[from]; clueVisits[to] = clueVisits[from]; clueWins[to] = clueWins[from];
        }

        int Next(int below)
        {
            random ^= random << 13; random ^= random >> 17; random ^= random << 5;
            return (int)((ulong)random * (uint)below >> 32);
        }
    }
}

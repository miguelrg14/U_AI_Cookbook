// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace AICookbook.Minimax
{
    /// <summary>
    ///     Monte Carlo tree search with UCT (Kocsis and Szepesvári). It needs no evaluation function: it learns which
    ///     columns are good by playing many games to the end at random and counting who wins. Each iteration:
    ///     <list type="number">
    ///         <item>selection: walk down the tree it has built, picking at each node the child with the best UCT
    ///               value: its win rate plus a bonus that is larger the less it has been tried</item>
    ///         <item>expansion: add one move that has not been tried yet from the node it reached</item>
    ///         <item>simulation: play the rest of the game with random moves</item>
    ///         <item>backpropagation: count the result in every node on the way back up</item>
    ///     </list>
    ///     The column played in the end is the one tried most often. Where minimax looks at every move to a fixed depth,
    ///     the tree grows unevenly: deep along the promising lines, shallow along the bad ones.
    /// </summary>
    public class MonteCarloTreeSearch
    {
        /// <summary> Iterations (simulated games) per decision </summary>
        public int Iterations = 10000;
        /// <summary> Weight of the exploration bonus: higher tries the less visited columns more often </summary>
        public double Exploration = 1.41;

        /// <summary> Statistics of one column at the root after the last search </summary>
        public struct ColumnStats
        {
            public int Column;
            public int Visits;
            /// <summary> Share of the simulated games through this column won by the player who searched (draws count half) </summary>
            public double WinRate;
        }

        // Statistics of the last search
        public readonly List<ColumnStats> RootColumns = new List<ColumnStats>();
        /// <summary> Nodes of the tree built by the last search </summary>
        public int TreeSize { get; private set; }
        /// <summary> Deepest node of the tree, in moves from the root </summary>
        public int TreeDepth { get; private set; }
        /// <summary> Positions visited: steps down the tree plus the moves of every random game </summary>
        public long Positions { get; private set; }

        readonly Random random;

        class Node
        {
            public readonly Node Parent;
            public readonly int Column;
            /// <summary> The player who played <see cref="Column"/> to reach this node </summary>
            public readonly int Mover;
            public readonly List<Node> Children = new List<Node>();
            public List<int> Untried;
            public int Visits;
            /// <summary> Games won by <see cref="Mover"/> through this node (draws count half) </summary>
            public double Wins;
            /// <summary> The game is over in this node: the mover won, or the board is full </summary>
            public bool Terminal;
            /// <summary> The move into this node connected four </summary>
            public bool WonByMover;
            public int Depth;

            public Node(Node parent, int column, int mover)
            {
                Parent = parent;
                Column = column;
                Mover = mover;
                Depth = parent == null ? 0 : parent.Depth + 1;
            }
        }

        public MonteCarloTreeSearch(int seed = 1) => random = new Random(seed);

        /// <summary> Best column for <paramref name="player"/>. Works on a copy: the board is not changed </summary>
        public SearchResult Search(int[,] board, int player)
        {
            RootColumns.Clear();
            Positions = 0;
            int columns = ConnectFourRules.Columns(board), rows = ConnectFourRules.Rows(board);
            var root = new Node(null, -1, ConnectFourRules.Opponent(player)) { Untried = ConnectFourRules.ValidMoves(board) };
            TreeSize = 1;
            TreeDepth = 0;
            if (root.Untried.Count == 0) return new SearchResult { Column = -1 };

            var work = new int[columns, rows];
            var heights = new int[columns]; // free cells left in each column
            int iterations = Math.Max(1, Iterations);

            for (int iteration = 0; iteration < iterations; iteration++)
            {
                Array.Copy(board, work, board.Length);
                for (int c = 0; c < columns; c++)
                {
                    int free = 0;
                    while (free < rows && work[c, free] == ConnectFourRules.Empty) free++;
                    heights[c] = free;
                }

                // 1. Selection
                Node node = root;
                while (!node.Terminal && node.Untried.Count == 0)
                {
                    node = BestChild(node);
                    Place(work, heights, node.Column, node.Mover);
                    Positions++;
                }

                // 2. Expansion
                if (!node.Terminal)
                {
                    int pick = random.Next(node.Untried.Count);
                    int column = node.Untried[pick];
                    node.Untried.RemoveAt(pick);
                    int mover = ConnectFourRules.Opponent(node.Mover);
                    var child = new Node(node, column, mover);
                    int row = Place(work, heights, column, mover);
                    Positions++;
                    child.WonByMover = Wins(work, column, row, mover);
                    child.Terminal = child.WonByMover || Full(heights);
                    child.Untried = child.Terminal ? new List<int>() : Playable(heights);
                    node.Children.Add(child);
                    node = child;
                    TreeSize++;
                    if (node.Depth > TreeDepth) TreeDepth = node.Depth;
                }

                // 3. Simulation: winner of a random game from here (0 for a draw)
                int winner = Simulate(work, heights, node);

                // 4. Backpropagation
                for (Node n = node; n != null; n = n.Parent)
                {
                    n.Visits++;
                    if (winner == 0) n.Wins += 0.5;
                    else if (winner == n.Mover) n.Wins += 1.0;
                }
            }

            Node best = null;
            foreach (Node child in root.Children)
            {
                RootColumns.Add(new ColumnStats { Column = child.Column, Visits = child.Visits, WinRate = child.Wins / Math.Max(1, child.Visits) });
                if (best == null || child.Visits > best.Visits) best = child;
            }
            RootColumns.Sort((a, b) => a.Column.CompareTo(b.Column));

            double rate = best.Wins / Math.Max(1, best.Visits);
            return new SearchResult { Column = best.Column, Score = (int)Math.Round(rate * 100.0), Nodes = Positions };
        }

        Node BestChild(Node node)
        {
            Node best = null;
            double bestValue = double.NegativeInfinity;
            double logVisits = Math.Log(node.Visits);
            foreach (Node child in node.Children)
            {
                double value = child.Wins / child.Visits + Exploration * Math.Sqrt(logVisits / child.Visits);
                if (value > bestValue)
                {
                    bestValue = value;
                    best = child;
                }
            }
            return best;
        }

        int Simulate(int[,] work, int[] heights, Node node)
        {
            if (node.Terminal) return node.WonByMover ? node.Mover : 0;

            int player = ConnectFourRules.Opponent(node.Mover);
            int columns = heights.Length;
            var playable = new int[columns];
            while (true)
            {
                int count = 0;
                for (int c = 0; c < columns; c++)
                    if (heights[c] > 0) playable[count++] = c;
                if (count == 0) return 0;

                int column = playable[random.Next(count)];
                int row = Place(work, heights, column, player);
                Positions++;
                if (Wins(work, column, row, player)) return player;
                player = ConnectFourRules.Opponent(player);
            }
        }

        static int Place(int[,] work, int[] heights, int column, int player)
        {
            int row = --heights[column];
            work[column, row] = player;
            return row;
        }

        static bool Full(int[] heights)
        {
            foreach (int h in heights)
                if (h > 0) return false;
            return true;
        }

        static List<int> Playable(int[] heights)
        {
            var moves = new List<int>(heights.Length);
            for (int c = 0; c < heights.Length; c++)
                if (heights[c] > 0) moves.Add(c);
            return moves;
        }

        /// <summary> Four in line through the piece just placed at (column, row) </summary>
        static bool Wins(int[,] work, int column, int row, int player)
        {
            return Count(work, column, row, player, 1, 0) >= ConnectFourRules.Connect
                   || Count(work, column, row, player, 0, 1) >= ConnectFourRules.Connect
                   || Count(work, column, row, player, 1, 1) >= ConnectFourRules.Connect
                   || Count(work, column, row, player, 1, -1) >= ConnectFourRules.Connect;
        }

        static int Count(int[,] work, int column, int row, int player, int dc, int dr)
        {
            int columns = work.GetLength(0), rows = work.GetLength(1);
            int count = 1;
            for (int c = column + dc, r = row + dr; c >= 0 && c < columns && r >= 0 && r < rows && work[c, r] == player; c += dc, r += dr) count++;
            for (int c = column - dc, r = row - dr; c >= 0 && c < columns && r >= 0 && r < rows && work[c, r] == player; c -= dc, r -= dr) count++;
            return count;
        }
    }
}

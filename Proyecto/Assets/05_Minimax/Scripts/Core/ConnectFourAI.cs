// Miguel Rodríguez Gallego
using System;
using System.Diagnostics;

namespace AICookbook.Minimax
{
    public enum PlayerKind { Human, Random, Minimax, Negamax, Aspiration, Engine, MonteCarlo }

    /// <summary>
    ///     One side of the game when it is played by the computer: chooses a column with the algorithm of its
    ///     <see cref="Kind"/> and keeps statistics of what each decision cost (positions visited and time).
    /// </summary>
    public class ConnectFourAI
    {
        public PlayerKind Kind;
        /// <summary> How many moves ahead it looks (its own and the opponent's) </summary>
        public int Depth = 4;
        /// <summary> Aspiration only: half width of the window around the expected score </summary>
        public int AspirationWindow = 25;
        /// <summary> The first move is random, so games between two AIs are not always the same </summary>
        public bool RandomFirstMove = true;

        public SearchResult LastSearch { get; private set; }
        public double LastMilliseconds { get; private set; }
        public int Decisions { get; private set; }
        public long TotalNodes { get; private set; }
        public double TotalMilliseconds { get; private set; }
        public int ReSearches { get; private set; }

        /// <summary> Engine only: iterative deepening, transposition table, move ordering and opening book </summary>
        public readonly SearchEngine Engine = new SearchEngine();
        /// <summary> MonteCarlo only: tree search guided by random games instead of an evaluation </summary>
        public readonly MonteCarloTreeSearch MonteCarlo;

        readonly Random random;
        int? previousScore;

        public ConnectFourAI(PlayerKind kind, int depth, int seed)
        {
            Kind = kind;
            Depth = depth;
            random = new Random(seed);
            MonteCarlo = new MonteCarloTreeSearch(seed + 1000);
        }

        public static string NameOf(PlayerKind kind) => kind switch
        {
            PlayerKind.Negamax => "Negamax α-β",
            PlayerKind.Engine => "Engine",
            PlayerKind.MonteCarlo => "MCTS",
            _ => kind.ToString(),
        };

        /// <summary> Chooses a column for <paramref name="player"/>. Works on a copy: the board is not changed </summary>
        public int ChooseMove(int[,] board, int player)
        {
            int[,] copy = (int[,])board.Clone();
            var timer = Stopwatch.StartNew();

            SearchResult result;
            // The engine with its book opens from the book instead of at random; MCTS is random enough by itself
            bool randomOpening = RandomFirstMove && !(Kind == PlayerKind.Engine && Engine.UseBook) && Kind != PlayerKind.MonteCarlo;
            if (Kind == PlayerKind.Random || (randomOpening && ConnectFourRules.IsEmpty(copy)))
            {
                var moves = ConnectFourRules.ValidMoves(copy);
                result = new SearchResult { Column = moves.Count > 0 ? moves[random.Next(moves.Count)] : -1 };
            }
            else
            {
                result = Kind switch
                {
                    PlayerKind.Minimax => AdversarialSearch.Minimax(copy, Depth, player),
                    PlayerKind.Negamax => AdversarialSearch.Negamax(copy, Depth, player),
                    PlayerKind.Aspiration => Aspiration(copy, player),
                    PlayerKind.Engine => Engine.Search(copy, player),
                    PlayerKind.MonteCarlo => MonteCarlo.Search(copy, player),
                    _ => throw new InvalidOperationException($"{Kind} does not search"),
                };
            }

            timer.Stop();
            LastSearch = result;
            LastMilliseconds = timer.Elapsed.TotalMilliseconds;
            Decisions++;
            TotalNodes += result.Nodes;
            TotalMilliseconds += LastMilliseconds;
            if (result.ReSearched) ReSearches++;
            return result.Column;
        }

        SearchResult Aspiration(int[,] board, int player)
        {
            // expect the score of the previous turn; on the first turn, the static evaluation
            int expected = previousScore ?? BoardEvaluator.Evaluate(board, player);
            SearchResult result = AdversarialSearch.Aspiration(board, Depth, player, expected, AspirationWindow);
            previousScore = result.Score;
            return result;
        }

        public void ResetStats()
        {
            LastSearch = default;
            LastMilliseconds = 0;
            Decisions = 0;
            TotalNodes = 0;
            TotalMilliseconds = 0;
            ReSearches = 0;
            previousScore = null;
        }
    }
}

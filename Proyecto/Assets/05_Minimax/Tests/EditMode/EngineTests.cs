// Miguel Rodríguez Gallego
using System;
using NUnit.Framework;

namespace AICookbook.Minimax.Tests
{
    /// <summary>
    ///     The game engine: with every technique switched on it must decide like plain Negamax at the same depth,
    ///     each technique must save work, and the opening book must answer only positions it knows.
    /// </summary>
    public class EngineTests
    {
        const int P1 = 1, P2 = 2;

        static int[,] Board(params (int column, int player)[] moves)
        {
            var board = new int[7, 6];
            foreach (var (column, player) in moves)
                ConnectFourRules.Drop(board, column, player);
            return board;
        }

        static int[,] RandomPosition(int seed, int moves, out int toMove)
        {
            var random = new Random(seed);
            var board = new int[7, 6];
            toMove = P1;
            for (int i = 0; i < moves; i++)
            {
                var valid = ConnectFourRules.ValidMoves(board);
                ConnectFourRules.Drop(board, valid[random.Next(valid.Count)], toMove);
                if (ConnectFourRules.IsWin(board, toMove)) return null;
                toMove = ConnectFourRules.Opponent(toMove);
            }
            return board;
        }

        /// <summary> No time limit, fixed depth: comparable with Negamax </summary>
        static SearchEngine FixedDepth(int depth, bool table = true, bool ordering = true) => new SearchEngine
        {
            TimeBudgetMs = int.MaxValue, MaxDepth = depth, UseTable = table, UseOrdering = ordering, UseBook = false,
        };

        [Test]
        public void Engine_GivesTheSameScoreAsNegamax([Range(0, 14)] int seed, [Values(true, false)] bool table, [Values(true, false)] bool ordering)
        {
            var board = RandomPosition(seed, 4 + seed % 10, out int toMove);
            if (board == null) Assert.Ignore("Random game already finished");
            const int depth = 5;

            SearchResult negamax = AdversarialSearch.Negamax(board, depth, toMove);
            SearchResult engine = FixedDepth(depth, table, ordering).Search(board, toMove);

            Assert.AreEqual(negamax.Score, engine.Score, "score");
        }

        [Test]
        public void Engine_TakesAnImmediateWin_AndStopsSearching()
        {
            var board = Board((1, P1), (1, P2), (2, P1), (2, P2), (3, P1), (6, P2));
            var engine = new SearchEngine { TimeBudgetMs = 2000, UseBook = false };

            SearchResult result = engine.Search(board, P1);

            Assert.That(result.Column, Is.EqualTo(0).Or.EqualTo(4));
            Assert.AreEqual(BoardEvaluator.WinScore - 1, result.Score);
            Assert.IsTrue(engine.Solved, "a forced result ends the deepening");
        }

        [Test]
        public void Engine_BlocksTheOpponentsWin()
        {
            var board = Board((3, P1), (0, P2), (6, P1), (0, P2), (0, P2));

            Assert.AreEqual(0, new SearchEngine { TimeBudgetMs = 200, UseBook = false }.Search(board, P1).Column);
        }

        [Test]
        public void TranspositionTable_And_Ordering_SaveWork()
        {
            var board = Board((3, P1), (3, P2));
            const int depth = 8;

            long plain = FixedDepth(depth, false, false).Search(board, P1).Nodes;
            long ordered = FixedDepth(depth, false, true).Search(board, P1).Nodes;
            long both = FixedDepth(depth, true, true).Search(board, P1).Nodes;

            Assert.Less(ordered, plain, $"ordering: {ordered} vs {plain}");
            Assert.Less(both, ordered, $"table: {both} vs {ordered}");
        }

        [Test]
        public void IterativeDeepening_RespectsTheTimeBudget()
        {
            var engine = new SearchEngine { TimeBudgetMs = 50, UseBook = false };
            var watch = System.Diagnostics.Stopwatch.StartNew();

            SearchResult result = engine.Search(new int[7, 6], P1);

            Assert.Less(watch.ElapsedMilliseconds, 400, "stops soon after the budget");
            Assert.IsTrue(ConnectFourRules.IsValidMove(new int[7, 6], result.Column));
            Assert.Greater(engine.ReachedDepth, 0);
            for (int i = 1; i < engine.Iterations.Count; i++)
                Assert.AreEqual(engine.Iterations[i - 1].Depth + 1, engine.Iterations[i].Depth);
        }

        [Test]
        public void Search_DoesNotModifyTheBoard()
        {
            var board = Board((3, P1), (2, P2), (3, P1));
            var copy = (int[,])board.Clone();

            new SearchEngine { TimeBudgetMs = 50, UseBook = false }.Search(board, P2);

            CollectionAssert.AreEqual(copy, board);
        }

        [Test]
        public void Hash_DependsOnThePosition_NotOnTheMoveOrder()
        {
            var engine = new SearchEngine();
            var a = Board((3, P1), (2, P2), (4, P1));
            var b = Board((4, P1), (2, P2), (3, P1));
            var c = Board((3, P1), (4, P2), (2, P1));

            Assert.AreEqual(engine.Hash(a), engine.Hash(b));
            Assert.AreNotEqual(engine.Hash(a), engine.Hash(c));
        }

        // ---------------------------------------------------------------- opening book

        [Test]
        public void Book_KnowsTheEmptyBoard_AndPlaysTheCentre()
        {
            Assert.IsTrue(OpeningBook.TryGetMove(new int[7, 6], out int column));
            Assert.AreEqual(3, column);
        }

        [Test]
        public void Book_AnswersMirroredPositions_WithTheMirroredMove()
        {
            var left = Board((1, P1));
            var right = Board((5, P1));
            if (!OpeningBook.TryGetMove(left, out int a)) Assert.Inconclusive("position not in the book");

            Assert.IsTrue(OpeningBook.TryGetMove(right, out int b));
            Assert.AreEqual(6 - a, b);
        }

        [Test]
        public void Book_MovesAreLegal_AndUnknownPositionsAreNotAnswered()
        {
            Assert.Greater(OpeningBook.Count, 0);
            Assert.IsFalse(OpeningBook.TryGetMove(new int[8, 6], out _), "only the standard board");
            var deep = RandomPosition(3, 12, out _);
            if (deep != null) Assert.IsFalse(OpeningBook.TryGetMove(deep, out _), "deeper than the book");
        }

        [Test]
        public void Engine_UsesTheBook_OnlyWhenAllowed()
        {
            var withBook = new SearchEngine { TimeBudgetMs = 50 };
            withBook.Search(new int[7, 6], P1);
            Assert.IsTrue(withBook.FromBook);

            var without = new SearchEngine { TimeBudgetMs = 50, UseBook = false };
            without.Search(new int[7, 6], P1);
            Assert.IsFalse(without.FromBook);
        }
    }
}

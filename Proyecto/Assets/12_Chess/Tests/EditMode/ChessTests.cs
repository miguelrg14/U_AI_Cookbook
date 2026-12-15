// Miguel Rodríguez Gallego
using System;
using NUnit.Framework;

namespace AICookbook.Chess.Tests
{
    /// <summary>
    ///     Rules (checked with perft, the number of positions a few moves ahead, against the known counts),
    ///     notation, end of the game, and the engine: it finds mates, wins material, keeps its time and each
    ///     technique saves work.
    /// </summary>
    public class ChessTests
    {
        const string Kiwipete = "r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 0 1";

        // ---------------------------------------------------------------- rules

        [TestCase(Position.StartFen, 1, 20)]
        [TestCase(Position.StartFen, 2, 400)]
        [TestCase(Position.StartFen, 3, 8902)]
        [TestCase(Position.StartFen, 4, 197281)]
        [TestCase(Kiwipete, 1, 48)]
        [TestCase(Kiwipete, 2, 2039)]
        [TestCase(Kiwipete, 3, 97862)]
        [TestCase("8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - - 0 1", 4, 43238)]
        [TestCase("r3k2r/Pppp1ppp/1b3nbN/nP6/BBP1P3/q4N2/Pp1P2PP/R2Q1RK1 w kq - 0 1", 3, 9467)]
        [TestCase("rnbq1k1r/pp1Pbppp/2p5/8/2B5/8/PPP1NnPP/RNBQK2R w KQ - 1 8", 3, 62379)]
        public void Perft_MatchesTheKnownCounts(string fen, int depth, long expected)
        {
            Assert.AreEqual(expected, new Position(fen).Perft(depth));
        }

        [Test]
        public void MakeAndUnmake_RestoreThePosition_AndKeepTheHashInStep()
        {
            var position = new Position(Kiwipete);
            string fen = position.ToFen();
            ulong hash = position.Hash;
            foreach (Move move in position.LegalMoves())
            {
                position.MakeMove(move);
                Assert.AreEqual(position.ComputeHash(), position.Hash, $"hash after {move}");
                position.UnmakeMove();
            }
            Assert.AreEqual(fen, position.ToFen());
            Assert.AreEqual(hash, position.Hash);
        }

        [TestCase(Position.StartFen)]
        [TestCase(Kiwipete)]
        [TestCase("8/8/8/4k3/3Pp3/8/8/4K3 b - d3 0 40")]
        public void Fen_RoundTrips(string fen) => Assert.AreEqual(fen, new Position(fen).ToFen());

        [Test]
        public void Notation_IsStandardAlgebraic()
        {
            var position = new Position("r3k2r/8/8/8/8/2N3N1/1P6/R3K2R w KQkq - 0 1");
            Assert.AreEqual("O-O", position.ToSan(position.ParseUci("e1g1")));
            Assert.AreEqual("O-O-O", position.ToSan(position.ParseUci("e1c1")));
            Assert.AreEqual("Nce4", position.ToSan(position.ParseUci("c3e4")), "two knights reach e4");
            Assert.AreEqual("Rxa8+", position.ToSan(position.ParseUci("a1a8")));

            var promotion = new Position("8/4P3/8/8/8/8/8/k1K5 w - - 0 1");
            Assert.AreEqual("e8=Q", promotion.ToSan(promotion.ParseUci("e7e8q")));

            var mate = new Position("6k1/5ppp/8/8/8/8/5PPP/3R2K1 w - - 0 1");
            Assert.AreEqual("Rd8#", mate.ToSan(mate.ParseUci("d1d8")));
        }

        [TestCase("rnb1kbnr/pppp1ppp/8/4p3/6Pq/5P2/PPPPP2P/RNBQKBNR w KQkq - 1 3", GameResult.Checkmate)]
        [TestCase("7k/5Q2/6K1/8/8/8/8/8 b - - 0 1", GameResult.Stalemate)]
        [TestCase("8/8/4k3/8/8/3NK3/8/8 w - - 0 1", GameResult.InsufficientMaterial)]
        [TestCase("8/8/4k3/8/8/3RK3/8/8 w - - 100 80", GameResult.FiftyMoves)]
        [TestCase(Position.StartFen, GameResult.Playing)]
        public void Result_RecognisesTheEndOfTheGame(string fen, GameResult expected)
        {
            Assert.AreEqual(expected, new Position(fen).Result());
        }

        [Test]
        public void ThreefoldRepetition_IsADraw()
        {
            var position = new Position();
            for (int i = 0; i < 2; i++)
                foreach (string move in new[] { "g1f3", "g8f6", "f3g1", "f6g8" })
                    position.MakeMove(position.ParseUci(move));
            Assert.AreEqual(GameResult.Repetition, position.Result());
        }

        [Test]
        public void EnPassant_And_Promotion_Work()
        {
            var position = new Position("4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 2");
            Move enPassant = position.ParseUci("e5d6");
            Assert.AreEqual(Move.EnPassant, enPassant.Flag);
            position.MakeMove(enPassant);
            Assert.AreEqual(0, position.Board[Square.Parse("d5")], "the captured pawn is removed");

            var promotion = new Position("4k3/1P6/8/8/8/8/8/4K3 w - - 0 1");
            Assert.AreEqual(4 + 5, promotion.LegalMoves().Count, "four promotions and five king moves");
            promotion.MakeMove(promotion.ParseUci("b7b8n"));
            Assert.AreEqual(Piece.Knight, promotion.Board[Square.Parse("b8")]);
        }

        // ---------------------------------------------------------------- engine

        static ChessEngine Engine(int milliseconds = 1000) => new ChessEngine { TimeBudgetMs = milliseconds, UseBook = false };

        [TestCase("6k1/5ppp/8/8/8/8/5PPP/3R2K1 w - - 0 1", "d1d8", TestName = "Finds a back-rank mate")]
        [TestCase("r1bqkb1r/pppp1ppp/2n2n2/4p2Q/2B1P3/8/PPPP1PPP/RNB1K1NR w KQkq - 4 4", "h5f7", TestName = "Finds the scholar's mate")]
        [TestCase("6k1/pp4p1/2p5/2bp4/8/P5Pb/1P3rrP/2BRRN1K b - - 0 1", "g2g1", TestName = "Finds a mate in two")]
        public void Engine_FindsTheMate(string fen, string expected)
        {
            var engine = Engine();
            ChessSearchResult result = engine.Search(new Position(fen));
            Assert.AreEqual(expected, result.Move.Uci);
            Assert.IsTrue(ChessEngine.IsMateScore(result.Score) && result.Score > 0, ChessEngine.ScoreText(result.Score));
        }

        [Test]
        public void Engine_TakesAHangingQueen()
        {
            ChessSearchResult result = Engine(500).Search(new Position("4k3/8/8/3q4/8/8/3R4/3K4 w - - 0 1"));
            Assert.AreEqual("d2d5", result.Move.Uci);
        }

        [Test]
        public void Quiescence_AvoidsALosingCapture()
        {
            // Qxd5 wins a pawn but the queen is then taken by the c6 pawn: only the capture search sees it at depth 1
            var position = new Position("4k3/8/2p5/3p4/8/8/8/3QK3 w - - 0 1");
            var shallow = new ChessEngine { TimeBudgetMs = int.MaxValue, MaxDepth = 1, UseBook = false, UseQuiescence = false };
            var careful = new ChessEngine { TimeBudgetMs = int.MaxValue, MaxDepth = 1, UseBook = false };

            Assert.AreEqual("d1d5", shallow.Search(position).Move.Uci, "without quiescence the capture looks good");
            Assert.AreNotEqual("d1d5", careful.Search(position).Move.Uci);
        }

        [Test]
        public void Ordering_And_Table_SaveWork()
        {
            const string middlegame = "r1bq1rk1/pp2bppp/2n1pn2/2pp4/3P4/2PBPN2/PP1N1PPP/R1BQ1RK1 w - - 0 8";
            long Count(int depth, bool table, bool ordering) => new ChessEngine
            {
                TimeBudgetMs = int.MaxValue, MaxDepth = depth, UseTable = table, UseOrdering = ordering, UseBook = false,
            }.Search(new Position(middlegame)).Nodes;

            // without ordering depth 5 takes minutes: compare ordering at depth 4
            long plain = Count(4, false, false), ordered = Count(4, false, true);
            Assert.Less(ordered * 5, plain, $"ordering: {ordered} vs {plain}");
            // the table pays off once there are enough transpositions
            long withoutTable = Count(5, false, true), withTable = Count(5, true, true);
            Assert.Less(withTable, withoutTable, $"table: {withTable} vs {withoutTable}");
        }

        [Test]
        public void Engine_KeepsItsTimeBudget_AndDoesNotTouchThePosition()
        {
            var position = new Position(Kiwipete);
            string fen = position.ToFen();
            // Warm up first: on a cold CI runner the JIT makes depth 1 of the first search slow
            // enough that the engine stops there, so the timed search would prove nothing.
            Engine(100).Search(new Position(Kiwipete));
            var engine = Engine(400);
            var watch = System.Diagnostics.Stopwatch.StartNew();

            ChessSearchResult result = engine.Search(position);

            Assert.Less(watch.ElapsedMilliseconds, 1200);
            Assert.Greater(engine.ReachedDepth, 1);
            Assert.IsTrue(position.LegalMoves().Contains(result.Move));
            Assert.AreEqual(fen, position.ToFen());
            Assert.AreEqual(result.Move, engine.PrincipalVariation[0]);
        }

        [Test]
        public void Book_LinesAreLegal_AndTheEngineUsesThem()
        {
            Assert.Greater(OpeningBook.PositionCount, 100); // building it replays and checks every line
            var engine = new ChessEngine { TimeBudgetMs = 100 };
            ChessSearchResult result = engine.Search(new Position());
            Assert.IsTrue(engine.FromBook);
            Assert.IsNotNull(OpeningBook.NameOf(new Position(), result.Move));
        }

        [Test]
        public void Evaluation_IsSymmetric()
        {
            // the same position with colours swapped and the board mirrored must score the same for the side to move
            var white = new Position("rnbqkbnr/ppp2ppp/3p4/4p3/4P3/5N2/PPPP1PPP/RNBQKB1R w KQkq - 0 3");
            var black = new Position("rnbqkb1r/pppp1ppp/5n2/4p3/4P3/3P4/PPP2PPP/RNBQKBNR b KQkq - 0 3");
            Assert.AreEqual(Evaluation.Evaluate(white), Evaluation.Evaluate(black));
        }

        [Test]
        public void TwoEngines_PlayALegalGameToTheEnd()
        {
            var position = new Position();
            var engines = new[] { new ChessEngine(1) { TimeBudgetMs = 30 }, new ChessEngine(2) { TimeBudgetMs = 30 } };
            int moves = 0;
            while (position.Result() == GameResult.Playing && moves < 400)
            {
                Move move = engines[moves % 2].Search(position).Move;
                Assert.IsTrue(position.LegalMoves().Contains(move), $"move {moves}: {move}");
                position.MakeMove(move);
                moves++;
            }
            Assert.Pass($"{position.Result()} after {moves} moves");
        }
    }
}

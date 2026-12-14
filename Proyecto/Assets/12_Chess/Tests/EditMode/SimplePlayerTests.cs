// Miguel Rodríguez Gallego
using System;
using NUnit.Framework;

namespace AICookbook.Chess.Tests
{
    /// <summary> The players simpler than the engine: random, greedy and plain minimax, and how they rank </summary>
    public class SimplePlayerTests
    {
        const string BackRankMate = "6k1/5ppp/8/8/8/8/8/R5K1 w - - 0 1";
        /// <summary> Qxd5 wins a pawn and loses the queen to cxd5 </summary>
        const string PoisonedPawn = "4k3/8/2p5/3p4/8/8/8/3QK3 w - - 0 1";

        static SimplePlayer[] All() => new SimplePlayer[] { new RandomPlayer(1), new GreedyPlayer(1), new MinimaxPlayer(1) { SearchDepth = 2 } };

        [Test]
        public void EveryPlayer_PlaysALegalMove_AndLeavesThePositionAlone()
        {
            foreach (SimplePlayer player in All())
            {
                var position = new Position("r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 0 1");
                string before = position.ToFen();
                Move move = player.Choose(position);
                Assert.Contains(move, position.LegalMoves(), player.Name);
                Assert.AreEqual(before, position.ToFen(), player.Name);
            }
        }

        [Test]
        public void EveryPlayer_ReturnsNoMove_WhenThereIsNone()
        {
            var mated = new Position("R5k1/5ppp/8/8/8/8/8/6K1 b - - 0 1");
            foreach (SimplePlayer player in All()) Assert.IsTrue(player.Choose(mated).IsNone, player.Name);
        }

        [Test]
        public void GreedyAndMinimax_MateInOne()
        {
            var position = new Position(BackRankMate);
            foreach (SimplePlayer player in new SimplePlayer[] { new GreedyPlayer(1), new MinimaxPlayer(1) { SearchDepth = 1 }, new MinimaxPlayer(1) { SearchDepth = 3 } })
            {
                Assert.AreEqual("Ra8#", position.ToSan(player.Choose(position)), player.Name);
                Assert.IsTrue(ChessEngine.IsMateScore(player.Score), player.Name);
            }
        }

        [Test]
        public void Greedy_TakesThePoisonedPawn_MinimaxSeesTheRecapture()
        {
            var position = new Position(PoisonedPawn);
            for (int seed = 1; seed <= 5; seed++)
            {
                Assert.AreEqual("Qxd5", position.ToSan(new GreedyPlayer(seed).Choose(position)), "greedy never looks at the answer");
                Assert.AreNotEqual("Qxd5", position.ToSan(new MinimaxPlayer(seed) { SearchDepth = 2 }.Choose(position)), "two plies see cxd5");
            }
        }

        [Test]
        public void Minimax_LooksAtTheWholeTree_TheEngineAtAFractionOfIt()
        {
            var minimax = new MinimaxPlayer(1) { SearchDepth = 3 };
            minimax.Choose(new Position());
            // 20 + 400 + 8902 positions down to three plies, plus the root moves themselves
            Assert.Greater(minimax.Nodes, 8902);

            var engine = new ChessEngine(1) { UseBook = false, UseQuiescence = false, MaxDepth = 3, TimeBudgetMs = 60_000 };
            engine.Search(new Position());
            Assert.AreEqual(3, engine.ReachedDepth);
            Assert.Less(engine.Nodes * 3, minimax.Nodes, $"engine {engine.Nodes}, minimax {minimax.Nodes}");
        }

        [Test]
        public void Minimax_NodeLimit_StopsEarly_WithALegalMove()
        {
            var position = new Position();
            var minimax = new MinimaxPlayer(1) { SearchDepth = 4, NodeLimit = 5000 };
            Move move = minimax.Choose(position);
            Assert.Contains(move, position.LegalMoves());
            Assert.LessOrEqual(minimax.Nodes, 5001);
        }

        /// <summary> +1 when the first player wins, -1 when the second does, 0 for a draw or after 300 plies </summary>
        static int Play(SimplePlayer white, SimplePlayer black)
        {
            var position = new Position();
            for (int ply = 0; ply < 300; ply++)
            {
                GameResult result = position.Result();
                if (result == GameResult.Checkmate) return -position.SideToMove;
                if (result != GameResult.Playing) return 0;
                position.MakeMove((position.SideToMove == Piece.White ? white : black).Choose(position));
            }
            return 0;
        }

        static int Wins(Func<int, SimplePlayer> stronger, Func<int, SimplePlayer> weaker, int games)
        {
            int wins = 0;
            for (int game = 0; game < games; game++)
            {
                int result = game % 2 == 0 ? Play(stronger(game), weaker(game + 100)) : -Play(weaker(game + 100), stronger(game));
                if (result > 0) wins++;
                else if (result < 0) Assert.Fail($"game {game}: the weaker player won");
            }
            return wins;
        }

        [Test]
        public void Greedy_BeatsRandom()
        {
            Assert.GreaterOrEqual(Wins(seed => new GreedyPlayer(seed), seed => new RandomPlayer(seed), 6), 5);
        }

        [Test]
        public void MinimaxTwoPlies_BeatsGreedy()
        {
            Assert.GreaterOrEqual(Wins(seed => new MinimaxPlayer(seed) { SearchDepth = 2 }, seed => new GreedyPlayer(seed), 4), 3);
        }
    }
}

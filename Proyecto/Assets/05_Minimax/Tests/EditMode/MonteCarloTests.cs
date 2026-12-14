// Miguel Rodríguez Gallego
using NUnit.Framework;

namespace AICookbook.Minimax.Tests
{
    /// <summary> Monte Carlo tree search: finds wins and blocks without an evaluation, and gets stronger with more games </summary>
    public class MonteCarloTests
    {
        const int Yellow = 1, Red = 2;

        static ConnectFourMatch Play(params int[] columns)
        {
            var match = new ConnectFourMatch();
            foreach (int column in columns) Assert.GreaterOrEqual(match.Play(column), 0, $"column {column}");
            return match;
        }

        [Test]
        public void TakesAnImmediateWin()
        {
            var match = Play(0, 6, 1, 6, 2, 5); // yellow has three at the bottom and column 3 free
            for (int seed = 1; seed <= 3; seed++)
                Assert.AreEqual(3, new MonteCarloTreeSearch(seed) { Iterations = 2000 }.Search(match.Board, Yellow).Column);
        }

        [Test]
        public void BlocksTheOpponent()
        {
            var match = Play(0, 6, 1, 6, 2); // red to move, yellow threatens column 3
            for (int seed = 1; seed <= 3; seed++)
                Assert.AreEqual(3, new MonteCarloTreeSearch(seed) { Iterations = 2000 }.Search(match.Board, Red).Column);
        }

        [Test]
        public void Search_LeavesTheBoardAlone_AndAccountsForEveryGame()
        {
            var match = Play(3, 3, 2);
            var before = (int[,])match.Board.Clone();
            var mcts = new MonteCarloTreeSearch(1) { Iterations = 3000 };
            SearchResult result = mcts.Search(match.Board, Red);

            CollectionAssert.AreEqual(before, match.Board);
            Assert.IsTrue(ConnectFourRules.IsValidMove(match.Board, result.Column));
            Assert.AreEqual(7, mcts.RootColumns.Count, "every column was tried");
            int visits = 0, mostVisited = 0, chosenVisits = 0;
            foreach (var column in mcts.RootColumns)
            {
                visits += column.Visits;
                if (column.Visits > mostVisited) mostVisited = column.Visits;
                if (column.Column == result.Column) chosenVisits = column.Visits;
                Assert.That(column.WinRate, Is.InRange(0.0, 1.0));
            }
            Assert.AreEqual(3000, visits, "one game per iteration, each through one root column");
            Assert.AreEqual(mostVisited, chosenVisits, "it plays the column tried most");
            Assert.LessOrEqual(mcts.TreeSize, 3001, "at most one node added per iteration (none once a line reaches the end of the game)");
        }

        [Test]
        public void TheTreeGrowsDeeperAlongTheBestColumn()
        {
            var mcts = new MonteCarloTreeSearch(1) { Iterations = 5000 };
            SearchResult result = mcts.Search(new ConnectFourMatch().Board, Yellow);
            Assert.AreEqual(3, result.Column, "the centre is the best opening");
            int centre = mcts.RootColumns[3].Visits, edge = mcts.RootColumns[0].Visits;
            Assert.Greater(centre, 3 * edge, "most games go through the centre");
            Assert.GreaterOrEqual(mcts.TreeDepth, 4);
        }

        [Test]
        public void PlayerKind_UsesItAndBeatsRandom()
        {
            int wins = 0;
            for (int game = 0; game < 6; game++)
            {
                var match = new ConnectFourMatch();
                var players = new[] { new ConnectFourAI(PlayerKind.MonteCarlo, 1, game), new ConnectFourAI(PlayerKind.Random, 1, 100 + game) };
                players[0].MonteCarlo.Iterations = 1000;
                if (game % 2 == 1) (players[0], players[1]) = (players[1], players[0]);
                while (match.State == MatchState.Playing)
                    match.Play(players[match.CurrentPlayer - 1].ChooseMove(match.Board, match.CurrentPlayer));
                if (match.State == MatchState.Won && players[match.Winner - 1].Kind == PlayerKind.MonteCarlo) wins++;
            }
            Assert.AreEqual(6, wins);
        }

        [Test]
        public void MoreGames_PlayBetter()
        {
            int strongWins = 0, weakWins = 0;
            for (int game = 0; game < 8; game++)
            {
                var match = new ConnectFourMatch();
                var strong = new MonteCarloTreeSearch(game) { Iterations = 20000 };
                var weak = new MonteCarloTreeSearch(100 + game) { Iterations = 1000 };
                int strongPlayer = game % 2 == 0 ? Yellow : Red;
                while (match.State == MatchState.Playing)
                {
                    var mover = match.CurrentPlayer == strongPlayer ? strong : weak;
                    match.Play(mover.Search(match.Board, match.CurrentPlayer).Column);
                }
                if (match.Winner == strongPlayer) strongWins++;
                else if (match.Winner != 0) weakWins++;
            }
            Assert.Greater(strongWins, weakWins * 2, $"{strongWins} against {weakWins}");
        }
    }
}

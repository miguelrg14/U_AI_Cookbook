// Miguel Rodríguez Gallego
using NUnit.Framework;

namespace AICookbook.Minimax.Tests
{
    /// <summary>
    ///     Rules of a game of Connect Four (<see cref="ConnectFourMatch"/>): legal moves, turns, wins in every direction,
    ///     draws, and the AI players built on the searches.
    ///     The board is board[column, row] with row 0 at the top, so pieces fall towards row 5.
    /// </summary>
    public class MatchTests
    {
        const int Yellow = 1, Red = 2;

        /// <summary> Plays the columns in order, alternating players </summary>
        static ConnectFourMatch Play(params int[] columns)
        {
            var match = new ConnectFourMatch();
            foreach (int column in columns) Assert.GreaterOrEqual(match.Play(column), 0, $"column {column}");
            return match;
        }

        // ---------------------------------------------------------------- moves and turns

        [Test]
        public void EmptyBoard_EveryColumnIsPlayable_AndYellowStarts()
        {
            var match = new ConnectFourMatch();
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5, 6 }, ConnectFourRules.ValidMoves(match.Board));
            Assert.AreEqual(Yellow, match.CurrentPlayer);
            Assert.AreEqual(MatchState.Playing, match.State);
        }

        [Test]
        public void PiecesFallToTheBottom_AndTurnsAlternate()
        {
            var match = new ConnectFourMatch();
            Assert.AreEqual(5, match.Play(3));
            Assert.AreEqual(4, match.Play(3));
            Assert.AreEqual(Yellow, match.Board[3, 5]);
            Assert.AreEqual(Red, match.Board[3, 4]);
            Assert.AreEqual(Yellow, match.CurrentPlayer);
        }

        [Test]
        public void FullColumn_IsNoLongerPlayable()
        {
            var match = Play(2, 2, 2, 2, 2, 2);
            Assert.IsFalse(match.CanPlay(2));
            Assert.AreEqual(-1, match.Play(2));
            Assert.AreEqual(6, ConnectFourRules.ValidMoves(match.Board).Count);
        }

        // ---------------------------------------------------------------- wins

        [Test]
        public void FourStackedInAColumn_Wins()
        {
            var match = Play(3, 4, 3, 4, 3, 4, 3);
            Assert.AreEqual(MatchState.Won, match.State);
            Assert.AreEqual(Yellow, match.Winner);
            Assert.AreEqual(4, match.WinningLine.Count);
        }

        [Test]
        public void FourSideBySideInARow_Wins_EvenWhenTheLastPieceIsInTheMiddle()
        {
            var match = Play(0, 0, 1, 1, 3, 3, 2);
            Assert.AreEqual(Yellow, match.Winner);
            CollectionAssert.AreEquivalent(new[] { (0, 5), (1, 5), (2, 5), (3, 5) }, match.WinningLine);
        }

        [Test]
        public void FourInADiagonal_Wins()
        {
            // Yellow climbs from (0,5) to (3,2)
            var match = Play(0, 1, 1, 2, 2, 3, 2, 3, 3, 6, 3);
            Assert.AreEqual(MatchState.Won, match.State);
            Assert.AreEqual(Yellow, match.Winner);
        }

        [TestCase(0, 2, 1, 1, TestName = "Diagonal going down-right is a win")]
        [TestCase(0, 5, 1, -1, TestName = "Diagonal going up-right is a win")]
        [TestCase(3, 2, 1, 1, TestName = "Diagonal touching the right edge is a win")]
        public void Rules_FindDiagonals(int startColumn, int startRow, int columnStep, int rowStep)
        {
            var board = new int[7, 6];
            for (int i = 0; i < 4; i++) board[startColumn + i * columnStep, startRow + i * rowStep] = Yellow;
            Assert.IsTrue(ConnectFourRules.IsWin(board, Yellow));
            Assert.IsFalse(ConnectFourRules.IsWin(board, Red));
        }

        [Test]
        public void ThreeInARow_IsNotAWin()
        {
            var match = Play(0, 0, 1, 1, 2);
            Assert.AreEqual(MatchState.Playing, match.State);
        }

        [Test]
        public void NoMovesAfterTheGameEnds()
        {
            var match = Play(3, 4, 3, 4, 3, 4, 3);
            Assert.IsFalse(match.CanPlay(0));
            Assert.AreEqual(-1, match.Play(0));
        }

        [Test]
        public void FullBoardWithoutFourInLine_IsADraw()
        {
            // Columns 0-1 and 4-5 start yellow, 2-3 and 6 start red, and every column alternates colours:
            // no run is longer than two in any direction. Columns 0-3 are filled row by row, then 4-6.
            var match = Play(0, 2, 1, 3, 2, 0, 3, 1, 0, 2, 1, 3, 2, 0, 3, 1, 0, 2, 1, 3, 2, 0, 3, 1,
                             4, 6, 5, 4, 6, 5, 4, 6, 5, 4, 6, 5, 4, 6, 5, 4, 6, 5);

            Assert.AreEqual(MatchState.Draw, match.State);
            Assert.AreEqual(0, match.Winner);
            Assert.IsTrue(ConnectFourRules.IsFull(match.Board));
        }

        // ---------------------------------------------------------------- AI players

        [Test]
        public void AI_TakesAnImmediateWin([Values(PlayerKind.Minimax, PlayerKind.Negamax, PlayerKind.Aspiration)] PlayerKind kind)
        {
            var match = Play(0, 6, 1, 6, 2); // yellow has three at the bottom; red to move must block...
            match.Play(5);                   // ...but plays elsewhere: yellow can win in column 3
            var ai = new ConnectFourAI(kind, 3, 1) { RandomFirstMove = false };
            Assert.AreEqual(3, ai.ChooseMove(match.Board, Yellow));
        }

        [Test]
        public void AI_BlocksTheOpponent([Values(PlayerKind.Minimax, PlayerKind.Negamax, PlayerKind.Aspiration)] PlayerKind kind)
        {
            var match = Play(0, 6, 1, 6, 2); // red to move, yellow threatens column 3
            var ai = new ConnectFourAI(kind, 3, 1) { RandomFirstMove = false };
            Assert.AreEqual(3, ai.ChooseMove(match.Board, Red));
        }

        [Test]
        public void AI_DoesNotChangeTheRealBoard_AndRecordsItsCost()
        {
            var match = Play(3, 3);
            var before = (int[,])match.Board.Clone();
            var ai = new ConnectFourAI(PlayerKind.Negamax, 5, 1);
            ai.ChooseMove(match.Board, Yellow);

            CollectionAssert.AreEqual(before, match.Board);
            Assert.AreEqual(1, ai.Decisions);
            Assert.Greater(ai.TotalNodes, 0);
        }

        [Test]
        public void SearchBeatsRandom()
        {
            int searchWins = 0;
            for (int game = 0; game < 6; game++)
            {
                var match = new ConnectFourMatch();
                var players = new[] { new ConnectFourAI(PlayerKind.Negamax, 4, game), new ConnectFourAI(PlayerKind.Random, 1, 100 + game) };
                if (game % 2 == 1) (players[0], players[1]) = (players[1], players[0]);
                while (match.State == MatchState.Playing)
                    match.Play(players[match.CurrentPlayer - 1].ChooseMove(match.Board, match.CurrentPlayer));
                if (match.State == MatchState.Won && players[match.Winner - 1].Kind == PlayerKind.Negamax) searchWins++;
            }
            Assert.AreEqual(6, searchWins);
        }
    }
}

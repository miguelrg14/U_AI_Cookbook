// Miguel Rodríguez Gallego
using NUnit.Framework;

namespace AICookbook.MonteCarloTreeSearch.Tests
{
    public class TreeSearchTests
    {
        static HexBoard Board(params string[] rows)
        {
            var board = new HexBoard(rows.Length);
            for (int r = 0; r < rows.Length; r++)
                for (int c = 0; c < rows.Length; c++)
                    board.Stones[r * rows.Length + c] = rows[r][c] == 'R' ? Side.Red : rows[r][c] == 'B' ? Side.Blue : Side.None;
            return board;
        }

        [Test] public void RedJoinsLeftAndRightAndBlueTopAndBottom()
        {
            Assert.AreEqual(Side.Red, Board("...", "RRR", "...").Winner());
            Assert.AreEqual(Side.Blue, Board(".B.", ".B.", ".B.").Winner());
            Assert.AreEqual(Side.None, Board("RR.", "...", "BB.").Winner());
        }

        [Test] public void TheTwoShortDiagonalsAreNotNeighbours()
        {
            // Up and to the right touches; down and to the right does not
            Assert.AreEqual(Side.Red, Board("..R", ".R.", "R..").Winner());
            Assert.AreEqual(Side.None, Board("R..", ".R.", "..R").Winner());
        }

        [Test] public void AFullBoardHasExactlyOneWinner()
        {
            var random = new System.Random(4);
            for (int game = 0; game < 300; game++)
            {
                var board = new HexBoard(7);
                for (int i = 0; i < board.Cells; i++) board.Stones[i] = random.Next(2) == 0 ? Side.Red : Side.Blue;
                Assert.AreNotEqual(board.Joined(board.Stones, Side.Red), board.Joined(board.Stones, Side.Blue));
            }
        }

        [Test] public void TheWinningChainGoesFromEdgeToEdgeWithoutGaps()
        {
            var board = Board("RR..", "BRR.", "BBRR", "B..B");
            var chain = board.WinningChain();
            Assert.AreEqual(Side.Red, board.Winner());
            Assert.AreEqual(0, chain[0] % 4);
            Assert.AreEqual(3, chain[chain.Count - 1] % 4);
            for (int i = 1; i < chain.Count; i++)
            {
                bool touch = false;
                for (int k = 0; k < 6; k++) touch |= board.Neighbours[chain[i - 1] * 6 + k] == chain[i];
                Assert.IsTrue(touch);
            }
        }

        [TestCase(Method.RandomGames), TestCase(Method.Uct), TestCase(Method.Rave)]
        public void TakesTheMoveThatWinsAtOnce(Method method)
        {
            var board = new HexBoard(5);
            foreach (int cell in new[] { 10, 0, 11, 1, 13, 2, 14, 3 }) board.Play(cell); // Red is missing the middle
            var search = new TreeSearch(board, method, 1, 100000);
            search.Search(3000);
            Assert.AreEqual(12, search.Move(search.Best()));
            Assert.AreEqual(1f, search.Rate(search.Best()));
        }

        [TestCase(Method.Uct), TestCase(Method.Rave)]
        public void BlocksWhatWouldLose(Method method)
        {
            var board = new HexBoard(5);
            foreach (int cell in new[] { 10, 4, 11, 9, 13, 24, 14 }) board.Play(cell); // Blue to move
            var search = new TreeSearch(board, method, 1, 100000);
            search.Search(3000);
            Assert.AreEqual(12, search.Move(search.Best()));
        }

        [Test] public void TheVisitsOfTheRepliesAddUp()
        {
            var search = new TreeSearch(new HexBoard(7), Method.Uct, 3, 100000);
            search.Search(5000);
            int sum = 0;
            for (int i = search.First(0); i < search.First(0) + search.Children(0); i++) sum += search.Visits(i);
            Assert.AreEqual(5000, search.Visits(0));
            Assert.AreEqual(5000, sum);
        }

        [Test] public void FollowingAMoveKeepsWhatWasLearnedUnderIt()
        {
            var board = new HexBoard(7);
            var search = new TreeSearch(board, Method.Rave, 3, 200000);
            search.Search(8000);
            int best = search.Best(), visits = search.Visits(best), reply = search.Best(best), move = search.Move(reply), replyVisits = search.Visits(reply);
            float rate = search.Rate(reply);
            int before = search.Count, cell = search.Move(best);
            board.Play(cell);
            search.Follow(cell);
            Assert.AreEqual(visits, search.Visits(0));
            Assert.AreEqual(move, search.Move(search.Best()));
            Assert.AreEqual(replyVisits, search.Visits(search.Best()));
            Assert.AreEqual(rate, search.Rate(search.Best()));
            Assert.Less(search.Count, before);
            AssertTreeIsSound(search, 0, board.Cells - 1);
            search.Search(2000);
            AssertTreeIsSound(search, 0, board.Cells - 1);
        }

        static void AssertTreeIsSound(TreeSearch search, int node, int free)
        {
            if (search.Children(node) == 0) return;
            Assert.AreEqual(free, search.Children(node));
            int sum = 0;
            for (int i = search.First(node); i < search.First(node) + search.Children(node); i++)
            {
                sum += search.Visits(i);
                AssertTreeIsSound(search, i, free - 1);
            }
            Assert.LessOrEqual(sum, search.Visits(node));
        }

        [Test] public void AFullTreeKeepsSearching()
        {
            var search = new TreeSearch(new HexBoard(9), Method.Uct, 1, 500);
            search.Search(4000);
            Assert.LessOrEqual(search.Count, 500);
            Assert.AreEqual(4000, search.Visits(0));
        }

        [Test] public void TheSameSeedThinksTheSame()
        {
            var a = new TreeSearch(new HexBoard(7), Method.Rave, 9, 100000);
            var b = new TreeSearch(new HexBoard(7), Method.Rave, 9, 100000);
            a.Search(2000); b.Search(2000);
            Assert.AreEqual(a.Best(), b.Best());
            Assert.AreEqual(a.Rate(a.Best()), b.Rate(b.Best()));
        }

        [Test] public void OpeningInTheMiddleIsBetterThanInACorner()
        {
            var search = new TreeSearch(new HexBoard(7), Method.Rave, 2);
            search.Search(5000);
            int cell = search.Move(search.Best());
            Assert.That(cell / 7, Is.InRange(1, 5));
            Assert.That(cell % 7, Is.InRange(1, 5));
        }

        [TestCase(Method.Uct, Method.RandomGames), TestCase(Method.Rave, Method.Uct)]
        public void WinsMostGamesWithTheSameNumberOfRandomGames(Method strong, Method weak)
        {
            int wins = 0;
            const int games = 12;
            for (int g = 0; g < games; g++)
            {
                var board = new HexBoard(7);
                Side side = g % 2 == 0 ? Side.Red : Side.Blue;
                var red = new TreeSearch(board, side == Side.Red ? strong : weak, g + 1, 60000);
                var blue = new TreeSearch(board, side == Side.Red ? weak : strong, g + 100, 60000);
                int cell = new System.Random(g / 2).Next(board.Cells);
                while (true)
                {
                    board.Play(cell); red.Follow(cell); blue.Follow(cell);
                    if (board.Winner() != Side.None) break;
                    var turn = board.Turn == Side.Red ? red : blue;
                    turn.Search(400);
                    cell = turn.Move(turn.Best());
                }
                if (board.Winner() == side) wins++;
            }
            Assert.GreaterOrEqual(wins, 8);
        }
    }
}

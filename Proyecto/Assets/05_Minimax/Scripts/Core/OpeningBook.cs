// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Text;

namespace AICookbook.Minimax
{
    /// <summary>
    ///     Best moves for the first plies of a standard 7×6 game, so the engine doesn't spend its time where the
    ///     answer is always the same. The book was not typed in: <see cref="Build"/> made it with this project's own
    ///     <see cref="SearchEngine"/> searching each position for a long time, and the result was pasted in
    ///     <see cref="Entries"/>. Mirrored positions share an entry.
    /// </summary>
    public static class OpeningBook
    {
        public const int Columns = 7, Rows = 6;

        /// <summary> Position key (see <see cref="Key"/>) → column to play </summary>
        // Generated with Build(3, 1500): every position up to 3 moves, 1.5 s each
        static readonly Dictionary<string, int> Entries = new Dictionary<string, int>
        {
            { "//////", 3 }, // depth 15, score 8
            { "1//////", 3 }, // depth 15, score 5
            { "12//////", 3 }, // depth 16, score 0
            { "121//////", 3 }, // depth 15, score 5
            { "12/1/////", 3 }, // depth 15, score 5
            { "12//1////", 3 }, // depth 16, score -2
            { "12///1///", 3 }, // depth 15, score 0
            { "12////1//", 3 }, // depth 15, score 4
            { "12/////1/", 3 }, // depth 16, score -4
            { "12//////1", 3 }, // depth 15, score 5
            { "1/2/////", 3 }, // depth 14, score -2
            { "11/2/////", 3 }, // depth 13, score 6
            { "1/21/////", 4 }, // depth 15, score 3
            { "1/2/1////", 2 }, // depth 13, score 7
            { "1/2//1///", 3 }, // depth 15, score 3
            { "1/2///1//", 4 }, // depth 14, score -6
            { "1/2////1/", 4 }, // depth 14, score -4
            { "1/2/////1", 4 }, // depth 15, score 5
            { "1//2////", 3 }, // depth 14, score -3
            { "11//2////", 3 }, // depth 15, score 12
            { "1/1/2////", 1 }, // depth 14, score -3
            { "1//21////", 3 }, // depth 15, score 4
            { "1//2/1///", 3 }, // depth 16, score -7
            { "1//2//1//", 4 }, // depth 14, score -5
            { "1//2///1/", 2 }, // depth 14, score -3
            { "1//2////1", 3 }, // depth 15, score 12
            { "1///2///", 3 }, // depth 15, score 3
            { "11///2///", 3 }, // depth 14, score 7
            { "1/1//2///", 3 }, // depth 14, score 6
            { "1//1/2///", 3 }, // depth 15, score 14
            { "1///21///", 3 }, // depth 14, score -3
            { "1///2/1//", 3 }, // depth 16, score 5
            { "1///2//1/", 3 }, // depth 15, score 14
            { "1///2///1", 3 }, // depth 15, score 14
            { "1////2//", 3 }, // depth 16, score 0
            { "11////2//", 3 }, // depth 15, score 16
            { "1/1///2//", 3 }, // depth 16, score 5
            { "1//1//2//", 3 }, // depth 15, score 6
            { "1///1/2//", 3 }, // depth 15, score 0
            { "1////21//", 3 }, // depth 15, score 10
            { "1////2/1/", 1 }, // depth 14, score -4
            { "1/////2/", 3 }, // depth 14, score -1
            { "11/////2/", 3 }, // depth 15, score 9
            { "1/1////2/", 3 }, // depth 15, score 11
            { "1//1///2/", 3 }, // depth 16, score -3
            { "1///1//2/", 3 }, // depth 15, score 1
            { "1////1/2/", 4 }, // depth 14, score -5
            { "1/////21/", 3 }, // depth 15, score 9
            { "1//////2", 3 }, // depth 15, score 9
            { "11//////2", 3 }, // depth 15, score 4
            { "1/1/////2", 3 }, // depth 16, score -4
            { "1//1////2", 3 }, // depth 15, score 5
            { "1///1///2", 3 }, // depth 15, score -1
            { "1////1//2", 3 }, // depth 14, score -5
            { "1/////1/2", 3 }, // depth 14, score -5
            { "1//////21", 3 }, // depth 16, score -2
            { "/1/////", 3 }, // depth 15, score 5
            { "2/1/////", 4 }, // depth 15, score 8
            { "21/1/////", 4 }, // depth 14, score -4
            { "2/11/////", 3 }, // depth 15, score 4
            { "2/1/1////", 3 }, // depth 14, score -5
            { "2/1//1///", 3 }, // depth 15, score 3
            { "2/1///1//", 2 }, // depth 15, score 2
            { "2/1////1/", 3 }, // depth 14, score -4
            { "/12/////", 3 }, // depth 16, score 3
            { "1/12/////", 3 }, // depth 15, score 9
            { "/121/////", 3 }, // depth 15, score 4
            { "/12/1////", 3 }, // depth 16, score -2
            { "/12//1///", 2 }, // depth 15, score -3
            { "/12///1//", 2 }, // depth 15, score 4
            { "/12////1/", 3 }, // depth 15, score 7
            { "/12/////1", 3 }, // depth 15, score 6
            { "/1/2////", 2 }, // depth 14, score -3
            { "/11/2////", 1 }, // depth 15, score 4
            { "/1/21////", 2 }, // depth 14, score -6
            { "/1/2/1///", 3 }, // depth 16, score -3
            { "/1/2//1//", 4 }, // depth 14, score -5
            { "/1/2///1/", 2 }, // depth 14, score -4
            { "/1//2///", 3 }, // depth 15, score 4
            { "/11//2///", 3 }, // depth 14, score 4
            { "/1/1/2///", 3 }, // depth 15, score 15
            { "/1//21///", 3 }, // depth 14, score -4
            { "/1//2/1//", 3 }, // depth 16, score 6
            { "/1//2//1/", 3 }, // depth 15, score 13
            { "/1///2//", 3 }, // depth 15, score 7
            { "/11///2//", 3 }, // depth 15, score 11
            { "/1/1//2//", 3 }, // depth 14, score -5
            { "/1//1/2//", 3 }, // depth 15, score 3
            { "/1///21//", 3 }, // depth 15, score 5
            { "/1////2/", 3 }, // depth 16, score 5
            { "/11////2/", 3 }, // depth 16, score -1
            { "/1/1///2/", 3 }, // depth 15, score 4
            { "/1//1//2/", 2 }, // depth 16, score -15
            { "/1///1/2/", 2 }, // depth 14, score -7
            { "/1////21/", 3 }, // depth 15, score 8
            { "/1/////2", 3 }, // depth 16, score 5
            { "/11/////2", 3 }, // depth 15, score 2
            { "/1/1////2", 3 }, // depth 16, score -5
            { "/1//1///2", 2 }, // depth 16, score -13
            { "/1///1//2", 3 }, // depth 15, score 2
            { "/1/////21", 3 }, // depth 15, score 4
            { "//1////", 3 }, // depth 16, score -2
            { "2//1////", 3 }, // depth 16, score 5
            { "21//1////", 3 }, // depth 14, score -5
            { "2//11////", 3 }, // depth 16, score -10
            { "2//1/1///", 4 }, // depth 16, score -13
            { "2//1//1//", 3 }, // depth 16, score -3
            { "/2/1////", 1 }, // depth 14, score 0
            { "/21/1////", 1 }, // depth 13, score 0
            { "/2/11////", 2 }, // depth 14, score -9
            { "/2/1/1///", 3 }, // depth 15, score 2
            { "/2/1//1//", 5 }, // depth 14, score -7
            { "//12////", 3 }, // depth 15, score 11
            { "1//12////", 3 }, // depth 16, score 1
            { "/1/12////", 3 }, // depth 16, score 0
            { "//121////", 3 }, // depth 15, score 0
            { "//12/1///", 1 }, // depth 15, score -2
            { "//12//1//", 3 }, // depth 16, score 2
            { "//12///1/", 3 }, // depth 16, score 1
            { "//12////1", 2 }, // depth 15, score 5
            { "//1/2///", 3 }, // depth 16, score -5
            { "//11/2///", 2 }, // depth 16, score 0
            { "//1/21///", 3 }, // depth 16, score -2
            { "//1/2/1//", 2 }, // depth 15, score 11
            { "//1//2//", 2 }, // depth 14, score -1
            { "//11//2//", 2 }, // depth 14, score -7
            { "//1/1/2//", 3 }, // depth 15, score 2
            { "//1//21//", 3 }, // depth 14, score -9
            { "//1///2/", 3 }, // depth 16, score 7
            { "//11///2/", 3 }, // depth 15, score 1
            { "//1/1//2/", 1 }, // depth 16, score -17
            { "//1///21/", 3 }, // depth 15, score 2
            { "//1////2", 3 }, // depth 15, score 20
            { "//11////2", 3 }, // depth 16, score -8
            { "//1/1///2", 1 }, // depth 14, score -20
            { "//1////21", 3 }, // depth 16, score -4
            { "///1///", 3 }, // depth 15, score 1
            { "2///1///", 3 }, // depth 14, score 11
            { "21///1///", 3 }, // depth 15, score 1
            { "2///11///", 4 }, // depth 14, score -20
            { "/2//1///", 3 }, // depth 14, score 7
            { "/21//1///", 3 }, // depth 15, score -1
            { "/2//11///", 3 }, // depth 15, score -9
            { "//2/1///", 3 }, // depth 16, score 8
            { "//21/1///", 3 }, // depth 16, score -11
            { "//2/11///", 3 }, // depth 16, score -15
            { "///12///", 3 }, // depth 14, score -1
            { "1///12///", 3 }, // depth 15, score 10
            { "/1//12///", 2 }, // depth 15, score 3
            { "//1/12///", 4 }, // depth 15, score 2
            { "///121///", 3 }, // depth 14, score -7
        };

        public static int Count => Entries.Count;

        /// <summary> Book move for the position, if it is in the book (standard board only) </summary>
        public static bool TryGetMove(int[,] board, out int column)
        {
            column = -1;
            if (ConnectFourRules.Columns(board) != Columns || ConnectFourRules.Rows(board) != Rows) return false;
            if (Entries.TryGetValue(Key(board, false), out column)) return true;
            if (Entries.TryGetValue(Key(board, true), out column))
            {
                column = Columns - 1 - column;
                return true;
            }
            column = -1;
            return false;
        }

        /// <summary>
        ///     The pieces of each column from the bottom up, columns separated by '/': "/ / /1/ / /" without the spaces
        ///     is a yellow piece in the centre. <paramref name="mirrored"/> reads the columns right to left.
        /// </summary>
        public static string Key(int[,] board, bool mirrored)
        {
            int columns = ConnectFourRules.Columns(board), rows = ConnectFourRules.Rows(board);
            var key = new StringBuilder();
            for (int i = 0; i < columns; i++)
            {
                int column = mirrored ? columns - 1 - i : i;
                if (i > 0) key.Append('/');
                for (int row = rows - 1; row >= 0 && board[column, row] != ConnectFourRules.Empty; row--)
                    key.Append(board[column, row]);
            }
            return key.ToString();
        }

        /// <summary>
        ///     Searches every position up to <paramref name="plies"/> moves deep for <paramref name="millisecondsPerPosition"/>
        ///     and returns the book as C# source lines. Slow: run it offline, not in the game.
        /// </summary>
        public static List<string> Build(int plies, int millisecondsPerPosition)
        {
            var engine = new SearchEngine { TimeBudgetMs = millisecondsPerPosition, UseBook = false };
            var lines = new List<string>();
            var seen = new HashSet<string>();
            var board = new int[Columns, Rows];

            void Visit(int ply, int toMove)
            {
                string key = Key(board, false);
                if (seen.Contains(key) || seen.Contains(Key(board, true))) return;
                seen.Add(key);

                engine.Clear();
                var result = engine.Search(board, toMove);
                lines.Add($"            {{ \"{key}\", {result.Column} }}, // depth {engine.ReachedDepth}, score {result.Score}");

                if (ply >= plies) return;
                foreach (int column in ConnectFourRules.ValidMoves(board))
                {
                    int row = ConnectFourRules.Drop(board, column, toMove);
                    if (!ConnectFourRules.IsWin(board, toMove)) Visit(ply + 1, ConnectFourRules.Opponent(toMove));
                    ConnectFourRules.Undo(board, column, row);
                }
            }

            Visit(0, 1);
            return lines;
        }
    }
}
